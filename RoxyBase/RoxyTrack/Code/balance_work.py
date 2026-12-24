"""balance_work.py — balance-only ран от q_rest_work (рабочая стойка idle A073 f0).

Зачем: anchor-реран показал, что политика УЖЕ стоит на q_rest_work (dev 0.0009), но падает за 1.57 с.
PD-бейзлайн ctrl=q_rest_work держит 5.00 с, значит физика позволяет — задача обучения БАЛАНСУ, а не anchor.

Постановка (по приказу):
- выход политики = q_rest_work + residual; residual zero-init (последний слой = 0, bias = 0) => старт = рабочая стойка;
- reward = 1.0·alive + 0.3·tilt + 0.3·CoM(world CoM vs support polygon, margin) − 0.5·anchor_work, БЕЗ jerk;
- старт: stand_work_clip (idle A073 f0 ×150), рефлексы 0.30×, малые толчки по root (6 Н·с, p=0.03);
- σ малая (по умолчанию 0.0005): замер noise-sensitivity показал σ=.005 уже роняет 5.00→1.85 с;
- 200k шагов, rollout 2048, epochs 2, minibatch 256, lr 1e-4, авто-KL (kl_target 0.08), NaN-guards, truncation bootstrap.
- контроль «zero vs learned»: константный ctrl=q_rest_work (zero residual) vs обученная политика на STAND_work (50 эп.).
"""
import argparse, json, os, sys, time
import numpy as np
import torch
import torch.nn as nn

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from track_env import RoxyTrackEnv  # noqa: E402
from ppo_track2 import Critic, torso_up_y  # noqa: E402
from bc_train_fast import Policy  # noqa: E402

ROOT = os.path.dirname(HERE)
BC = os.path.join(ROOT, "Data", "bc")
STAND_WORK = os.path.join(BC, "stand_work_clip.npz")
Q_WORK = os.path.join(BC, "q_rest_work.npy")

W_ALIVE, W_TILT, W_COM, W_ANCHOR = 1.0, 0.3, 0.3, 0.5
SIG_COM = 0.15
MARGIN0 = 0.0925   # запас CoM в рабочей стойке на старте (замерено diag_balance_stand_work.py)


def _hull(P):
    P = sorted(set(map(tuple, P)))
    if len(P) < 3:
        return P

    def cross(o, a, b):
        return (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])
    lo = []
    for q in P:
        while len(lo) >= 2 and cross(lo[-2], lo[-1], q) <= 0:
            lo.pop()
        lo.append(q)
    up = []
    for q in reversed(P):
        while len(up) >= 2 and cross(up[-2], up[-1], q) <= 0:
            up.pop()
        up.append(q)
    return lo[:-1] + up[:-1]


def support_margin(env):
    """Горизонтальный запас мирового CoM до границы опорного полигона (м). <0 — CoM вне опоры.
    Диагностика 12-24: root-relative CoM слеп к падению (r_com .98 при margin -.57) — поэтому мировая система."""
    m = env.m
    ys = env._sole_heights(env.d)
    pts = []
    for i, g in enumerate(env._sole):
        if ys[i] < 0.01:
            c = env.d.geom_xpos[g]; R = env.d.geom_xmat[g].reshape(3, 3)
            ax = R[:, 2] * m.geom_size[g, 1]
            for sgn in (-1, 1):
                pts.append((c[0] + sgn * ax[0], c[2] + sgn * ax[2]))
    if len(pts) < 2:
        return -0.5
    H = _hull(pts); com = env.d.subtree_com[1]
    best = 1e9; inside = True
    for i in range(len(H)):
        a = H[i]; b = H[(i + 1) % len(H)]
        ex, ez = b[0] - a[0], b[1] - a[1]; L = np.hypot(ex, ez)
        if L < 1e-9:
            continue
        nx, nz = -ez / L, ex / L
        d = (com[0] - a[0]) * nx + (com[2] - a[1]) * nz
        if d < 0:
            inside = False
        best = min(best, d)
    return float(best if inside else -abs(best))
ET_H, ET_UP = 0.6, 0.5


def build_actor(obs_dim, act_dim, hidden=256, sigma=0.0005):
    a = Policy(obs_dim, act_dim, hidden)
    with torch.no_grad():
        a.mean.zero_(); a.std.fill_(1.0)
        a.net[-1].weight.zero_(); a.net[-1].bias.zero_()
    a.log_std = nn.Parameter(torch.full((act_dim,), float(np.log(sigma))))
    return a


class ResidualActor(nn.Module):
    """policy output = base (q_rest_work) + net(obs). Сохраняем state_dict Policy + base."""
    def __init__(self, pol, base):
        super().__init__()
        self.pol = pol
        self.register_buffer("base", torch.as_tensor(np.asarray(base), dtype=torch.float32))

    def forward(self, x):
        return self.pol(x) + self.base


class BalanceWorkRoll:
    def __init__(self, env, rng, q_work, max_steps=150, push=6.0, push_prob=0.03):
        self.env = env; self.rng = rng; self.max_steps = max_steps
        self.push = push; self.push_prob = push_prob
        self.q_work = np.asarray(q_work, float)
        self.hr = np.maximum((env.hi - env.lo) / 2.0, 1e-6)
        self.ep_lens = []
        self.agg = {"alive": 0.0, "tilt": 0.0, "com": 0.0, "anchor": 0.0, "steps": 0.0, "ret": 0.0, "n": 0, "margin": 0.0}

    def start(self):
        env = self.env
        env._cache.clear(); env.set_clip(STAND_WORK)
        env.reset(frame=0)
        self.steps = 0; self.obs = env.obs()
        self.root0 = env.d.qpos[0:3].copy()
        self.com0 = env.d.subtree_com[1].copy()
        return self.obs

    def step(self, res):
        """res — residual действия (ctrl = q_work + res)."""
        env = self.env
        if self.push_prob > 0 and self.rng.random() < self.push_prob:
            j = self.rng.uniform(-1, 1, 2) * self.push
            env.d.qvel[0] += j[0] / 96.74; env.d.qvel[2] += j[1] / 96.74
        a_ctrl = np.clip(self.q_work + np.asarray(res, float), env.lo, env.hi)
        env.step(a_ctrl); self.steps += 1
        h = float(env.d.qpos[1])
        pos, quat, tilt, fy = env.model_state()
        up = torso_up_y(quat)
        margin = support_margin(env)
        r_alive = 1.0 if (h >= ET_H and up >= ET_UP) else 0.0
        r_tilt = max(0.0, 1.0 - abs(np.degrees(np.arccos(np.clip(up, -1, 1)))) / 60.0)
        # CoM: мировой CoM против опорного полигона. 1.0 = запас >= MARGIN0 (как в стойке на старте), 0 = на границе/вне.
        r_com = float(np.clip(margin / MARGIN0, 0.0, 1.0))
        dq = (env.d.qpos[env.qadr] - self.q_work) / self.hr
        anchor = -W_ANCHOR * float(np.mean(dq ** 2))
        rew = W_ALIVE * r_alive + W_TILT * r_tilt * r_alive + W_COM * r_com * r_alive + anchor
        term = (h < ET_H) or (up < ET_UP)
        trunc = (not term) and (self.steps >= self.max_steps)
        self.obs = env.obs()
        self.agg["alive"] += r_alive; self.agg["tilt"] += r_tilt * r_alive; self.agg["com"] += r_com * r_alive
        self.agg["anchor"] += anchor; self.agg["steps"] += 1; self.agg["ret"] += rew; self.agg["n"] += 1
        self.agg["margin"] = self.agg.get("margin", 0.0) + margin
        return self.obs, float(rew), term, trunc


def eval_stand_work(env, actor, n_ep=50, seconds=5.0, seed=7, push=0.0, push_prob=0.0):
    """STAND_work: политика (ResidualActor) на stand_work_clip, 5 с cap.
    push>0 — те же толчки, что в обучении (zero-policy там 4.6–4.8 с — это и есть контроль «zero vs learned»)."""
    qw = np.load(Q_WORK); hr = np.maximum((env.hi - env.lo) / 2.0, 1e-6)
    env._cache.clear(); env.set_clip(STAND_WORK); T = env.T
    rng = np.random.default_rng(seed + 1000)
    sv = []; dv = []
    for e in range(n_ep):
        env.reset(frame=0); dev = []
        for k in range(int(seconds * 30)):
            if push > 0 and rng.random() < push_prob:
                j = rng.uniform(-1, 1, 2) * push
                env.d.qvel[0] += j[0] / 96.74; env.d.qvel[2] += j[1] / 96.74
            with torch.no_grad():
                a = actor(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
            env.step(np.clip(a, env.lo, env.hi))
            dq = (env.d.qpos[env.qadr] - qw) / hr
            dev.append(float(np.mean(dq ** 2)))
            if env.d.qpos[1] < ET_H: break
        sv.append((k + 1) / 30.0); dv.append(float(np.mean(dev)) if dev else 0.0)
    return {"surv_mean": round(float(np.mean(sv)), 2), "surv_std": round(float(np.std(sv)), 2),
            "n_ep": n_ep, "dev_sq": round(float(np.mean(dv)), 5),
            "frac_ge_4s": round(float(np.mean(np.array(sv) >= 4.0)), 2)}


def eval_constant_push(env, q_work, n_ep=50, seconds=5.0, push=6.0, push_prob=0.03, seed=7):
    """zero-policy (ctrl=q_rest_work constant) с теми же толчками, что в обучении."""
    rng = np.random.default_rng(seed + 1000)
    env._cache.clear(); env.set_clip(STAND_WORK); T = env.T
    sv = []
    for e in range(n_ep):
        env.reset(frame=0)
        for k in range(int(seconds * 30)):
            if push > 0 and rng.random() < push_prob:
                j = rng.uniform(-1, 1, 2) * push
                env.d.qvel[0] += j[0] / 96.74; env.d.qvel[2] += j[1] / 96.74
            env.step(np.clip(q_work, env.lo, env.hi))
            if env.d.qpos[1] < ET_H: break
        sv.append((k + 1) / 30.0)
    return {"surv_mean": round(float(np.mean(sv)), 2), "surv_std": round(float(np.std(sv)), 2),
            "n_ep": n_ep, "frac_ge_4s": round(float(np.mean(np.array(sv) >= 4.0)), 2)}


def eval_constant(env, q_work, n_ep=50, seconds=5.0):
    """zero-policy: ctrl = q_rest_work всегда (zero residual)."""
    env._cache.clear(); env.set_clip(STAND_WORK); T = env.T
    sv = []
    for e in range(n_ep):
        env.reset(frame=0)
        for k in range(int(seconds * 30)):
            env.step(np.clip(q_work, env.lo, env.hi))
            if env.d.qpos[1] < ET_H: break
        sv.append((k + 1) / 30.0)
    return {"surv_mean": round(float(np.mean(sv)), 2), "surv_std": round(float(np.std(sv)), 2),
            "n_ep": n_ep, "frac_ge_4s": round(float(np.mean(np.array(sv) >= 4.0)), 2)}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--steps", type=int, default=200000)
    ap.add_argument("--rollout", type=int, default=2048)
    ap.add_argument("--epochs", type=int, default=2)
    ap.add_argument("--minibatch", type=int, default=256)
    ap.add_argument("--lr", type=float, default=1e-4)
    ap.add_argument("--lr_floor", type=float, default=3e-5)
    ap.add_argument("--ent", type=float, default=0.0)
    ap.add_argument("--sigma", type=float, default=0.03)
    ap.add_argument("--kl_target", type=float, default=0.08)
    ap.add_argument("--reflex_scale", type=float, default=0.3)
    ap.add_argument("--push", type=float, default=6.0)
    ap.add_argument("--push_prob", type=float, default=0.03)
    ap.add_argument("--seed", type=int, default=0)
    ap.add_argument("--out", default=os.path.join(BC, "balance_work.pt"))
    args = ap.parse_args()
    torch.manual_seed(args.seed); np.random.seed(args.seed)
    rng = np.random.default_rng(args.seed)
    env = RoxyTrackEnv()
    if args.reflex_scale > 0:
        _r = env.ensure_reflex(True, True)
        _r.spring *= args.reflex_scale; _r.damper *= args.reflex_scale; _r.vest_k *= args.reflex_scale
    q_work = np.load(Q_WORK).astype(np.float64)
    obs_dim = env.obs_dim; act_dim = env.nu
    actor = build_actor(obs_dim, act_dim, 256, args.sigma)
    ractor = ResidualActor(actor, q_work)
    critic = Critic(obs_dim)
    opt = torch.optim.Adam(list(actor.parameters()) + list(critic.parameters()), lr=args.lr)
    roll = BalanceWorkRoll(env, rng, q_work, push=args.push, push_prob=args.push_prob)
    obs = roll.start()
    rs_mean, rs_var, rs_n = 0.0, 1.0, 0
    t0 = time.time(); n_iter = args.steps // args.rollout
    logs = []; evlog = []
    # контроль zero vs learned ДО старта
    zero0 = eval_constant(env, q_work, n_ep=50)
    print("ZERO-policy (ctrl=q_work constant):", zero0, flush=True)
    print("init (residual 0, sigma %.4f):" % args.sigma, eval_stand_work(env, ractor, n_ep=50), flush=True)
    for it in range(n_iter):
        OB = []; AC = []; LP = []; RW = []; TERM = []; TRUNC = []; VA = []
        ep_lens = []
        a0 = roll.agg.copy()
        for st in range(args.rollout):
            ob = torch.as_tensor(roll.obs[None], dtype=torch.float32)
            with torch.no_grad():
                mu = actor(ob); sd = actor.log_std.exp()
                dist = torch.distributions.Normal(mu, sd)
                res = dist.sample(); v = critic(ob)
            res_np = res.numpy()[0]
            a_ctrl = np.clip(q_work + res_np, env.lo, env.hi)
            with torch.no_grad():
                lp = torch.distributions.Normal(mu, sd).log_prob(torch.as_tensor(res_np[None], dtype=torch.float32)).sum(-1)
            nobs, rew, term, trunc = roll.step(res_np)
            rs_n += 1
            if rs_n == 1: rs_mean = rew; rs_var = 1.0
            else:
                d = rew - rs_mean; rs_mean += d / rs_n
                rs_var = (1 - 1.0 / rs_n) * rs_var + d * (rew - rs_mean)
            OB.append(ob.numpy()[0]); AC.append(res_np.copy()); LP.append(float(lp))
            RW.append(rew / (rs_var ** 0.5 + 1e-6)); TERM.append(term); TRUNC.append(trunc); VA.append(float(v))
            if term or trunc:
                ep_lens.append(roll.steps); roll.start()
        with torch.no_grad():
            last_v = float(critic(torch.as_tensor(roll.obs[None], dtype=torch.float32)))
        OB = np.asarray(OB, np.float32); AC = np.asarray(AC, np.float32)
        LP = np.asarray(LP); RW = np.asarray(RW); TERM = np.asarray(TERM); TRUNC = np.asarray(TRUNC); VA = np.asarray(VA)
        adv = np.zeros(args.rollout); gae = 0.0
        for i in reversed(range(args.rollout)):
            nv = last_v if i == args.rollout - 1 else VA[i + 1]
            if TERM[i]: nv = 0.0
            delta = RW[i] + 0.99 * nv - VA[i]
            gae = delta + 0.99 * 0.95 * (0.0 if TERM[i] else gae)
            adv[i] = gae
        adv = (adv - adv.mean()) / (adv.std() + 1e-8)
        ret = adv + VA
        idx = np.arange(args.rollout)
        _kls = []
        for ep in range(args.epochs):
            rng.shuffle(idx)
            for s in range(0, args.rollout, args.minibatch):
                mb = idx[s:s + args.minibatch]
                ob = torch.from_numpy(OB[mb]); ac = torch.from_numpy(AC[mb]); old = torch.from_numpy(LP[mb])
                advb = torch.from_numpy(adv[mb]); retb = torch.from_numpy(ret[mb])
                mu = actor(ob)
                if not torch.isfinite(mu).all():
                    opt.zero_grad(); continue
                dist = torch.distributions.Normal(mu, actor.log_std.exp())
                nl = dist.log_prob(ac).sum(-1); ratio = (nl - old).exp()
                s1 = ratio * advb; s2 = torch.clamp(ratio, 0.8, 1.2) * advb
                pi = -torch.min(s1, s2).mean(); v = critic(ob); vl = ((v - retb) ** 2).mean()
                loss = pi + 0.5 * vl - args.ent * dist.entropy().sum(-1).mean()
                with torch.no_grad():
                    kl = float(((ratio - 1) - (nl - old)).mean())
                if not torch.isfinite(loss):
                    opt.zero_grad(); continue
                _snap = [prm.detach().clone() for prm in list(actor.parameters()) + list(critic.parameters())]
                opt.zero_grad(); loss.backward()
                _gn = torch.nn.utils.clip_grad_norm_(list(actor.parameters()) + list(critic.parameters()), 1.0)
                if not torch.isfinite(_gn):
                    with torch.no_grad():
                        for prm, oldp in zip(list(actor.parameters()) + list(critic.parameters()), _snap):
                            prm.copy_(oldp)
                    opt.zero_grad(); continue
                opt.step()
                if not all(torch.isfinite(prm).all() for prm in list(actor.parameters()) + list(critic.parameters())):
                    with torch.no_grad():
                        for prm, oldp in zip(list(actor.parameters()) + list(critic.parameters()), _snap):
                            prm.copy_(oldp)
                    opt.zero_grad(); continue
                _kls.append(kl)
            if len(_kls) and float(np.mean(_kls[-8:])) > 1.5 * args.kl_target:
                break
        surv_s = float(np.mean(ep_lens)) / 30.0 if ep_lens else 5.0
        da = {k: (roll.agg[k] - a0[k]) / max(1.0, roll.agg["n"] - a0["n"]) for k in ("alive", "tilt", "com", "anchor", "ret")}
        da["margin"] = (roll.agg.get("margin", 0.0) - a0.get("margin", 0.0)) / max(1.0, roll.agg["n"] - a0["n"])
        rec = {"it": it, "step": (it + 1) * args.rollout, "rew": float(RW.mean()), "surv_s": surv_s,
               "n_ep": len(ep_lens), "alive": da["alive"], "tilt": da["tilt"], "com": da["com"],
               "anchor": da["anchor"], "margin": da["margin"], "ret_per_step": da["ret"],
               "kl": float(np.mean(_kls)) if _kls else None,
               "sigma": float(actor.log_std.detach().exp().mean())}
        logs.append(rec)
        if it % 5 == 0:
            print("it %3d step %6d surv %.2f s (ep=%d) alive %.3f tilt %.3f com %.3f anchor %.4f ret %.3f kl %.4f sig %.5f t %.0fs" % (
                it, rec["step"], surv_s, len(ep_lens), da["alive"], da["tilt"], da["com"], da["anchor"], da["ret"],
                rec["kl"] or 0.0, rec["sigma"], time.time() - t0), flush=True)
        torch.save({"state_dict": actor.state_dict(), "obs_dim": obs_dim, "act_dim": act_dim, "hidden": 256,
                    "base": q_work.tolist(), "log_std": actor.log_std.detach().numpy().tolist(),
                    "note": "balance-work: residual around q_rest_work (idle A073 f0); reward alive+tilt+CoM+anchor .5; no jerk",
                    "iter": it + 1, "global_step": (it + 1) * args.rollout}, args.out)
        _gstep = (it + 1) * args.rollout
        if (it + 1) % 25 == 0:
            torch.save({"state_dict": actor.state_dict(), "obs_dim": obs_dim, "act_dim": act_dim, "hidden": 256,
                        "base": q_work.tolist(), "log_std": actor.log_std.detach().numpy().tolist(),
                        "note": "balance-work ck (residual around q_rest_work)", "iter": it + 1,
                        "global_step": _gstep}, args.out.replace(".pt", "_ck%dk.pt" % (_gstep // 1000)))
            ev = eval_stand_work(env, ractor, n_ep=50)
            evp = eval_stand_work(env, ractor, n_ep=50, push=args.push, push_prob=args.push_prob)
            zp = eval_constant_push(env, q_work, n_ep=50, push=args.push, push_prob=args.push_prob)
            sl = {"step": _gstep, "eval": ev, "eval_push": evp, "zero_push": zp, "log": [r for r in logs if r["step"] == _gstep]}
            evlog.append(sl)
            json.dump({"slices": evlog, "log": logs}, open(os.path.join(BC, "balance_work_eval.json"), "w"), indent=1)
            print("   EVAL@%d STAND_work %s | push: %s | ZERO push: %s" % (_gstep, json.dumps(ev), json.dumps(evp), json.dumps(zp)), flush=True)
    ev = eval_stand_work(env, ractor, n_ep=50)
    zero = eval_constant(env, q_work, n_ep=50)
    print("done. learned:", ev, "| zero:", zero, flush=True)
    json.dump({"eval": ev, "zero": zero, "log": logs}, open(os.path.join(BC, "balance_work_eval.json"), "w"), indent=1)


if __name__ == "__main__":
    main()
