"""ppo_track2.py — PPO от BC с полным логированием (KL/clip/entropy), adaptive-KL, curriculum, ET.

Отличия от ppo_track.py:
 - reward = reward_dm (DeepMimic-структура: pose 0.65, velocity 0.10, ee 0.15, com 0.10, alive 0.02)
 - curriculum: lam_reg (tilt/foot/jerk) растёт 0→1 за --warmup шагов; BC-anchor beta растёт/падает
 - ET: average link distance > 0.5 м (без ankle/toe), torso up.y < 0.8, height<0.6, MPJPE>0.8
 - логи: approx_kl, clip_fraction, entropy, reward/std, value_loss; adaptive KL (desired 0.01)
 - срезы eval на 50k/100k/200k/400k
"""
import argparse, csv, json, os, sys, time
import numpy as np
import torch
import torch.nn as nn

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from track_env import RoxyTrackEnv, bad_clip_ids  # noqa: E402
from roxy_model import NAMES  # noqa: E402
import reward_dm as RDM  # noqa: E402
from bc_train_fast import Policy  # noqa: E402

ROOT = os.path.dirname(HERE)
V4 = os.path.join(ROOT, "Data", "dataset_v4")
BC = os.path.join(ROOT, "Data", "bc")
EXCL = {"100STYLE"}
ET_LINK = 0.5
ET_TILT = 0.80
ET_H = 0.60
IDX = {n: i for i, n in enumerate(NAMES)}
EE_NAMES = ["Left Toe", "Right Toe", "Left Foot", "Right Foot", "Left Hand", "Right Hand"]
EE_IDX = [IDX[n] for n in EE_NAMES]
ET_IDX = [i for i, n in enumerate(NAMES) if ("ankle" not in n.lower() and "toe" not in n.lower()
                                              and n not in ("Left Foot", "Right Foot", "Left Toe", "Right Toe"))]


class Critic(nn.Module):
    def __init__(self, obs_dim, hidden=256):
        super().__init__()
        self.register_buffer("mean", torch.zeros(obs_dim))
        self.register_buffer("std", torch.ones(obs_dim))
        self.net = nn.Sequential(nn.Linear(obs_dim, hidden), nn.Tanh(), nn.Linear(hidden, hidden), nn.Tanh(), nn.Linear(hidden, 1))

    def forward(self, x):
        return self.net((x - self.mean) / self.std).squeeze(-1)


def torso_up_y(quat):
    """quat wxyz для Chest (index 2) -> вертикальная компонента up-вектора."""
    q = quat[IDX["Chest"]]
    w, x, y, z = q
    # up = rotate (0,1,0) by q
    uy = 1 - 2 * (x * x + z * z)
    return uy


class Roll:
    def __init__(self, env, rows, rng, push=8.0, max_steps=150, lam_reg=0.0):
        self.env = env; self.rows = rows; self.rng = rng; self.push = push
        self.max_steps = max_steps; self.lam_reg = lam_reg
        self.stable_frames = None
        self.nc_p = []; self.nc_r = []
        self.contact_curriculum = None
        self.link_thr = 0.5
        self.h_thr = 0.60
        self.tilt_thr = 0.80
        self.ep_lens = []
        self.ep_terms = []
        self.steps = 0

    def start(self):
        if getattr(self, "steps", 0) > 0:
            self.ep_lens.append(self.steps); self.ep_terms.append(False)   # незавершённый (обрезан rollout)
        env = self.env
        r = self.rows[int(self.rng.integers(0, len(self.rows)))]
        env._cache.clear(); env.set_clip(r["npz"]); self.stable_frames = None
        self.nc_p = []; self.nc_r = []
        self.contact_curriculum = None
        # RSI: 70% стартов — из «стабильных» кадров (малая скорость корня эталона), 30% — любые
        if self.stable_frames is None:
            env_local = env
            speeds = []
            for fr in range(0, max(2, env_local.T - 1), 3):
                p1, v1, q1 = env_local._ref_root(fr)
                speeds.append((float(np.linalg.norm(v1[0:3])), fr))
            speeds.sort()
            self.stable_frames = [fr for _, fr in speeds[:max(20, len(speeds) // 3)]]
        if self.rng.random() < 0.7 and self.stable_frames:
            f0 = int(self.stable_frames[int(self.rng.integers(0, len(self.stable_frames)))])
        else:
            f0 = int(self.rng.integers(0, max(1, env.T - 2)))
        env.reset(frame=f0)
        self.steps = 0; self.prev_a = None; self.obs = env.obs()
        try: self._prev_com = env.d.subtree_com[1].copy()
        except Exception: self._prev_com = None
        return self.obs

    def step(self, a):
        env = self.env
        if self.rng.random() < 0.02:
            j = self.rng.uniform(-1, 1, 2) * self.push
            env.d.qvel[0] += j[0] / 96.74; env.d.qvel[2] += j[1] / 96.74
        env.step(a); self.steps += 1
        t = min(env.frame, env.T - 1)
        pos, quat, tilt, fy = env.model_state()
        rpos, rquat, rtilt, rfy = env.ref_state(t)
        rp1, rv1, rq1 = env._ref_root(t)
        mv = np.concatenate([env.d.qvel[0:3], env.d.qvel[3:6]])
        # эталонные скорости корня
        t2 = min(t + 1, env.T - 1); t1 = max(t - 1, 0); dtt = max((t2 - t1) / 30.0, 1e-6)
        rv = np.zeros(6); rv[0:3] = (env.Q[t2][0:3] - env.Q[t1][0:3]) / dtt
        # угловая скорость эталона (упрощённо: из разности кватернионов)
        a1 = env.Q[t1][3:7]; a2 = env.Q[t2][3:7]
        dq = np.array([a2[0]*a1[0] + a2[1]*a1[1] + a2[2]*a1[2] + a2[3]*a1[3],
                       a2[1]*a1[0] - a2[0]*a1[1] - a2[3]*a1[2] + a2[2]*a1[3],
                       a2[2]*a1[0] + a2[3]*a1[1] - a2[0]*a1[2] - a2[1]*a1[3],
                       a2[3]*a1[0] - a2[2]*a1[1] + a2[1]*a1[2] - a2[0]*a1[3]])  # wxyz composition approx
        vn = np.linalg.norm(dq[1:]); rv[3:6] = (dq[1:] / max(vn, 1e-9)) * (2 * np.arctan2(vn, dq[0]) / dtt)
        ee_err = np.asarray(pos)[EE_IDX] - np.asarray(rpos)[EE_IDX]
        com = env.d.subtree_com[1]; rcom = env.ref_state(t)[0].mean(0)
        # CoM в root-relative (иначе терм вырождается: измеряет дрейф рута, а не баланс)
        com_rel = (com - env.d.qpos[0:3]) - (rcom - rp1)
        jv_err = env.d.qvel[env.dadr] - ((env.A[min(t + 1, env.T - 1)] - env.A[max(t - 1, 0)]) / (2 / 30.0))
        prev = self.prev_a if self.prev_a is not None else np.zeros(48)
        # capture point (ξ = com + v_com/ω0), ω0 = sqrt(g/h_com)
        _com = env.d.subtree_com[1]
        if getattr(self, "_prev_com", None) is None:
            _vcom = np.zeros(3)
        else:
            _vcom = (_com - self._prev_com) * 30.0
        self._prev_com = _com.copy()
        _w0 = float(np.sqrt(9.81 / max(float(_com[1]), 0.2)))
        _xi = _com + _vcom / _w0
        _rcom = np.asarray(rpos).mean(0)
        _xi_ref = _rcom + np.asarray(rv[0:3]) / _w0
        c = RDM.components(pos, rpos, quat, rquat, tilt,
                           np.array([fy[0] - rfy[0], fy[1] - rfy[1]]), a, prev,
                           root_vel=mv, ref_root_vel=rv, alive=float(env.d.qpos[1]) >= 0.30,
                           root_pos=env.d.qpos[0:3], ref_root_pos=rp1, ee_err=ee_err,
                           com_err=com_rel, joint_vel_err=jv_err, lam_reg=self.lam_reg,
                           cp_err=(_xi - _xi_ref)[[0, 2]],
                           ncon_err=float(env.policy_ncon() - env.ref_ncon(t)),
                           ncon_pol=env.policy_ncon(), ncon_ref=env.ref_ncon(t))
        # curriculum contact-приоритет: первые 200k..400k рана — pose .35 / contact .45 / flight .45
        _cur = getattr(self, "contact_curriculum", None)
        if _cur:
            _w = _cur
        else:
            _w = {}
        rew = RDM.total(c, w_pose=_w.get("pose"), w_contact=_w.get("contact"), w_flight=_w.get("flight"))
        _nc_p = env.policy_ncon(); _nc_r = env.ref_ncon(t)
        self.nc_p.append(_nc_p); self.nc_r.append(_nc_r)
        # ET: средняя дистанция (без ankle/toe) > 0.5, torso up<0.8, height<0.6, MPJPE>0.8
        d = np.linalg.norm(pos - rpos, axis=1)[ET_IDX].mean()
        _link_thr = self.link_thr   # ET-куррикулум: порог link-distance
        et = ((d > _link_thr) or (torso_up_y(quat) < self.tilt_thr)
              or (float(env.d.qpos[1]) < self.h_thr) or (c["e_pos"] > 0.8))
        trunc = (not et) and (env.frame >= env.T - 1 or self.steps >= self.max_steps)
        done = et or trunc
        self.prev_a = np.asarray(a, float).copy()
        self.obs = env.obs()
        return self.obs, float(rew), et, trunc, c, d


def evaluate(env, actor, rows, prefixes, seconds=5.0, frame0=0, seed=0):
    out = []
    for pref in prefixes:
        cand = [r for r in rows if r["clip_id"].startswith(pref)]
        if not cand: continue
        r = cand[0]; env._cache.clear(); env.set_clip(r["npz"]); env.reset(frame=min(frame0, env.T - 2))
        steps = int(seconds * 30); mp = []; hs = []
        for k in range(steps):
            with torch.no_grad():
                m = actor(torch.as_tensor(env.obs[None], dtype=torch.float32)).numpy()[0] if False else actor(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
            env.step(np.clip(m, env.lo, env.hi))
            t = min(env.frame, env.T - 1)
            pos, quat, tilt, fy = env.model_state(); rpos, rq, rt, rf = env.ref_state(t)
            mp.append(float(np.linalg.norm(pos - rpos, axis=1).mean())); hs.append(float(env.d.qpos[1]))
            # тот же ET, что в train
            _d = float(np.linalg.norm(pos - rpos, axis=1)[ET_IDX].mean())
            if (hs[-1] < ET_H) or (mp[-1] > 0.80) or (_d > ET_LINK) or (torso_up_y(quat) < ET_TILT) or env.frame >= env.T - 1:
                break
        out.append({"clip": pref, "survived_s": len(mp) / 30.0, "mpjpe": float(np.mean(mp)), "h_min": float(min(hs))})
    return out


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--steps", type=int, default=400000)
    ap.add_argument("--rollout", type=int, default=2048)
    ap.add_argument("--epochs", type=int, default=4)
    ap.add_argument("--minibatch", type=int, default=256)
    ap.add_argument("--lr", type=float, default=3e-4)
    ap.add_argument("--clip", type=float, default=0.2)
    ap.add_argument("--gamma", type=float, default=0.99)
    ap.add_argument("--lam", type=float, default=0.95)
    ap.add_argument("--ent", type=float, default=0.008)
    ap.add_argument("--push", type=float, default=8.0)
    ap.add_argument("--seed", type=int, default=0)
    ap.add_argument("--warmup", type=int, default=100000)
    ap.add_argument("--et_link", type=float, default=0.5)
    ap.add_argument("--et_link_lo", type=float, default=0.5)
    ap.add_argument("--et_link_hi", type=float, default=0.7)
    ap.add_argument("--et_curriculum", type=int, default=0)
    ap.add_argument("--reflex_scale", type=float, default=0.0)   # 0.30 = sweet spot
    ap.add_argument("--contact_curriculum", type=int, default=0)
    ap.add_argument("--desired_kl", type=float, default=0.02)
    ap.add_argument("--lr_floor", type=float, default=5e-5)
    ap.add_argument("--lr_abs_floor", type=float, default=1e-5)
    ap.add_argument("--lr_max", type=float, default=1e-4)
    ap.add_argument("--bc_beta", type=float, default=0.5)
    ap.add_argument("--init", default=os.path.join(BC, "bc_policy.pt"))
    ap.add_argument("--resume", default="")
    ap.add_argument("--out", default=os.path.join(BC, "ppo_policy.pt"))
    args = ap.parse_args()
    torch.manual_seed(args.seed); np.random.seed(args.seed)
    rng = np.random.default_rng(args.seed)

    env = RoxyTrackEnv()
    if args.reflex_scale > 0:
        _r = env.ensure_reflex(True, True)
        _r.spring *= args.reflex_scale; _r.damper *= args.reflex_scale; _r.vest_k *= args.reflex_scale
        print("reflexes ON, scale %.2f (k_ref eff %.4f)" % (args.reflex_scale, args.reflex_scale * 0.08), flush=True)
    else:
        env.ensure_reflex(False, False)
    bad = bad_clip_ids()
    rows = [r for r in csv.DictReader(open(os.path.join(V4, "dataset_manifest.csv"), encoding="utf-8"))
            if r["dataset"] not in EXCL and r["split"] == "train" and r["clip_id"] not in bad]
    rows_all = [r for r in csv.DictReader(open(os.path.join(V4, "dataset_manifest.csv"), encoding="utf-8"))
                if r["dataset"] not in EXCL and r["clip_id"] not in bad]

    start_iter = 0
    ck = torch.load(args.resume if args.resume else args.init, weights_only=False)
    actor = Policy(ck["obs_dim"], ck["act_dim"], ck["hidden"])
    actor.log_std = nn.Parameter(torch.zeros(ck["act_dim"]))   # placeholder; ниже init/resume
    _sd = dict(ck["state_dict"]); _ls = _sd.pop("log_std", None)
    actor.load_state_dict(_sd, strict=False)
    if args.resume and _ls is not None:
        actor.log_std.data.copy_(torch.tensor(_ls, dtype=torch.float32))
    # log_std по фактическому std выходов BC (по кэшу состояний)
    _std_init = torch.full((ck["act_dim"],), 0.11)
    try:
        _tr = np.load(os.path.join(BC, "cache_train.npz"))
        _Xb = torch.from_numpy(_tr["X"][:4000].astype(np.float32))
        with torch.no_grad():
            _outs = actor(_Xb).numpy()
        _s = _outs.std(0)
        _std_init = torch.clamp(torch.tensor(_s, dtype=torch.float32), 0.05, 0.30)
        print("log_std init from BC outputs: min %.3f max %.3f mean %.3f" % (float(_s.min()), float(_s.max()), float(_s.mean())), flush=True)
    except Exception as _e:
        print("log_std init fallback:", _e, flush=True)
    if not args.resume:
        actor.log_std = nn.Parameter(torch.log(_std_init))
    # замороженный BC-якорь (target-углы для warmup)
    bc_actor = Policy(ck["obs_dim"], ck["act_dim"], ck["hidden"]); bc_actor.load_state_dict({k: v for k, v in ck["state_dict"].items() if k != "log_std"}, strict=True); bc_actor.eval()
    for p in bc_actor.parameters(): p.requires_grad_(False)
    critic = Critic(ck["obs_dim"]); critic.mean.copy_(actor.mean); critic.std.copy_(actor.std)
    opt = torch.optim.Adam(list(actor.parameters()) + list(critic.parameters()), lr=args.lr)
    if args.resume:
        try:
            critic.load_state_dict(ck["critic"]); print("resume: critic restored", flush=True)
        except Exception as _e:
            print("resume critic load failed", _e, flush=True)
        # оптимизатор НЕ восстанавливаем: моменты Adam от старого lr дают KL-взрыв при resume
        print("resume: optimizer state NOT restored (fresh Adam), lr set to floor/cap", flush=True)
        start_iter = int(ck.get("global_step", 0)) // args.rollout
        _saved_lr = float(opt.param_groups[0]["lr"])
        args.lr = min(args.lr_max, max(args.lr_floor, _saved_lr))   # берём сохранённый lr, клампим в [5e-5, 1e-4]
        for g in opt.param_groups: g["lr"] = args.lr
        print("resume: start_iter", start_iter, "lr ->", args.lr, flush=True)

    class _RS: pass
    self_rs = _RS(); self_rs.mean = 0.0; self_rs.var = 1.0; self_rs.n = 0
    roll = Roll(env, rows, rng, push=args.push, max_steps=150, lam_reg=0.0)
    obs = roll.start()
    n_iter = args.steps // args.rollout
    _start_g = start_iter * args.rollout
    slices = list(range(int(_start_g) + 200000, int(_start_g) + args.steps + 1, 200000))
    logs = []; evlog = []
    t0 = time.time()
    for it in range(n_iter):
        gstep = (start_iter + it + 1) * args.rollout
        lam_reg = min(1.0, gstep / max(1, args.warmup))
        if args.contact_curriculum:
            _rel = gstep - start_iter * args.rollout
            if _rel < 400000:
                roll.contact_curriculum = {"pose": 0.35, "contact": 0.45, "flight": 0.45}
            else:
                roll.contact_curriculum = None
        if args.et_curriculum:
            _cur0 = start_iter * args.rollout
            _a = min(1.0, max(0.0, gstep - _cur0) / 200000.0)   # 0..1 за первые 200k ПОСЛЕ старта (учёт resume)
            roll.tilt_thr = 1.0 + (0.80 - 1.0) * _a  # 1.0 -> 0.8 (строже)
            roll.h_thr = 0.50 + (0.60 - 0.50) * _a   # 0.50 -> 0.60 (мягче)
            roll.link_thr = 0.70 + (0.50 - 0.70) * _a
        else:
            roll.link_thr = args.et_link
        roll.lam_reg = lam_reg
        beta = args.bc_beta * max(0.0, 1.0 - gstep / max(1, args.warmup))
        OB = []; AC = []; LP = []; RW = []; TERM = []; TRUNC = []; VA = []
        ep_km = []
        for st in range(args.rollout):
            ob = torch.as_tensor(roll.obs[None], dtype=torch.float32)
            with torch.no_grad():
                mu = actor(ob); sd = actor.log_std.exp()
                if not torch.isfinite(mu).all():
                    print("GUARD mu nan at it", it, "step", gstep, flush=True)
                    opt.zero_grad(); continue
                dist = torch.distributions.Normal(mu, sd)
                a = dist.sample(); lp = dist.log_prob(a).sum(-1); v = critic(ob)
            a_raw = a.numpy()[0]
            prev = roll.prev_a
            a_np = np.clip(a_raw, env.lo, env.hi)   # только clamp в лимиты (rate-limit убран: он искажает IS-ratio)
            with torch.no_grad():
                lp = torch.distributions.Normal(mu, sd).log_prob(torch.as_tensor(a_np[None], dtype=torch.float32)).sum(-1)
            nobs, rew, term, trunc, comps, dlink = roll.step(a_np)
            # running-нормализация reward (накопительное среднее/дисперсия, без сдвига знака)
            _n = getattr(self_rs, "n", 0) + 1
            if _n == 1:
                self_rs.mean = rew; self_rs.var = 1.0
            else:
                _d = rew - self_rs.mean
                self_rs.mean += _d / _n
                self_rs.var = (1 - 1.0 / _n) * self_rs.var + _d * (rew - self_rs.mean)
            self_rs.n = _n
            rew_n = rew / (self_rs.var ** 0.5 + 1e-6)
            OB.append(ob.numpy()[0]); AC.append(a_np.copy()); LP.append(float(lp)); RW.append(rew_n)
            TERM.append(term); TRUNC.append(trunc); VA.append(float(v))
            if term or trunc:
                ep_km.append((roll.steps, comps["e_pos"], dlink, term))
                roll.start()
        with torch.no_grad():
            last_v = float(critic(torch.as_tensor(roll.obs[None], dtype=torch.float32)))
        OB = np.asarray(OB, dtype=np.float32); AC = np.asarray(AC, dtype=np.float32)
        LP = np.asarray(LP); RW = np.asarray(RW); VA = np.asarray(VA)
        adv = np.zeros(args.rollout); gae = 0.0
        for i in reversed(range(args.rollout)):
            nv = last_v if i == args.rollout - 1 else VA[i + 1]
            if TERM[i]:
                nv = 0.0                      # терминация: ценности нет
            # truncated → bootstrap от V(s') (nv остаётся)
            delta = RW[i] + args.gamma * nv - VA[i]
            gae = delta + args.gamma * args.lam * (0.0 if TERM[i] else gae)
            adv[i] = gae
        adv = (adv - adv.mean()) / (adv.std() + 1e-8)
        ret = adv + VA
        idx = np.arange(args.rollout)
        kl_log = []; clipf = []; ents = []; vls = []
        es_hits = 0
        for ep in range(args.epochs):
            rng.shuffle(idx)
            _kl_ep = []
            for s in range(0, args.rollout, args.minibatch):
                mb = idx[s:s + args.minibatch]
                ob = torch.from_numpy(OB[mb]); ac = torch.from_numpy(AC[mb]); oldlp = torch.from_numpy(LP[mb])
                advb = torch.from_numpy(adv[mb]); retb = torch.from_numpy(ret[mb])
                mu = actor(ob); sd = actor.log_std.exp()
                if not torch.isfinite(mu).all():
                    print("GUARD mu nan at it", it, "step", gstep, flush=True)
                    opt.zero_grad(); continue
                dist = torch.distributions.Normal(mu, sd)
                newlp = dist.log_prob(ac).sum(-1)
                logratio = newlp - oldlp
                ratio = logratio.exp()
                with torch.no_grad():
                    approx_kl = float(((ratio - 1) - logratio).mean().item())
                    clip_frac = float(((ratio - 1).abs() > args.clip).float().mean().item())
                    if not np.isfinite(approx_kl): approx_kl = 0.0
                    if not np.isfinite(clip_frac): clip_frac = 0.0
                surr1 = ratio * advb; surr2 = torch.clamp(ratio, 1 - args.clip, 1 + args.clip) * advb
                pi_loss = -torch.min(surr1, surr2).mean()
                v = critic(ob); v_loss = ((v - retb) ** 2).mean()
                ent = dist.entropy().sum(-1).mean()
                loss = pi_loss + 0.5 * v_loss - args.ent * ent
                if beta > 0:
                    with torch.no_grad():
                        bc_a = bc_actor(ob)
                    loss = loss + beta * ((mu - bc_a) ** 2).mean()
                if not torch.isfinite(loss):
                    print("GUARD loss nan at it", it, "step", gstep, flush=True)
                    opt.zero_grad(); continue
                _snap = [prm.detach().clone() for prm in list(actor.parameters()) + list(critic.parameters())]
                opt.zero_grad(); loss.backward()
                _gn = torch.nn.utils.clip_grad_norm_(list(actor.parameters()) + list(critic.parameters()), 1.0)
                if not torch.isfinite(_gn):
                    print("GUARD grad nan at it", it, "step", gstep, flush=True)
                    with torch.no_grad():
                        for prm, old in zip(list(actor.parameters()) + list(critic.parameters()), _snap):
                            prm.copy_(old)
                    opt.zero_grad(); continue
                opt.step()
                if not all(torch.isfinite(prm).all() for prm in list(actor.parameters()) + list(critic.parameters())):
                    with torch.no_grad():
                        for prm, old in zip(list(actor.parameters()) + list(critic.parameters()), _snap):
                            prm.copy_(old)
                    opt.zero_grad(); continue
                _e = float(ent.item()); _v = float(v_loss.item())
                if not np.isfinite(_e): _e = 0.0
                if not np.isfinite(_v): _v = 0.0
                kl_log.append(approx_kl); clipf.append(clip_frac); ents.append(_e); vls.append(_v)
                _kl_ep.append(approx_kl)
                if float(np.mean(_kl_ep)) > 1.5 * args.desired_kl:
                    es_hits += 1; break
            if len(_kl_ep) and float(np.mean(_kl_ep)) > 1.5 * args.desired_kl:
                break   # rsl_rl-style early stop: не считаем следующие эпохи
        # adaptive KL: lr *= ... (одна коррекция за итерацию)
        mkl = float(np.mean(kl_log)); mkf = float(np.mean(clipf)); ment = float(np.mean(ents))
        # --- адаптация только по KL (clip не участвует), симметрично, с постоянным полом
        kl_lo = args.desired_kl            # 0.02
        kl_hi = 2.0 * args.desired_kl      # 0.04
        # аварийный клапан: при опасном KL разрешаем уход ниже штатного пола (до abs_floor)
        _lr_floor_now = args.lr_floor
        if mkl > 3.0 * args.desired_kl:
            _lr_floor_now = args.lr_abs_floor
        if mkl > kl_hi:
            args.lr *= 0.5
        elif mkl < kl_lo:
            args.lr *= 1.1
        args.lr = min(args.lr_max, max(_lr_floor_now, args.lr))
        for g in opt.param_groups: g["lr"] = args.lr
        rec = {"it": it, "steps": gstep, "rew_mean": float(RW.mean()), "rew_std": float(RW.std()),
               "kl": mkl, "clip_frac": mkf, "entropy": ment, "v_loss": float(np.mean(vls)),
               "lr": args.lr, "lam_reg": lam_reg, "beta": beta, "n_ep": len(ep_km),
               "ep_surv": float(np.mean(roll.ep_lens[-40:])) if roll.ep_lens else None,
               "ep_surv_s": (float(np.mean(roll.ep_lens[-40:])) / 30.0) if roll.ep_lens else None,
               "ep_frac_terminated": float(np.mean(roll.ep_terms[-40:])) if roll.ep_terms else None,
               "early_stops": es_hits,
               "ncon_pol": float(np.mean(roll.nc_p)) if roll.nc_p else None,
               "ncon_ref": float(np.mean(roll.nc_r)) if roll.nc_r else None,
               "flight_pol": float(np.mean(np.array(roll.nc_p) == 0)) if roll.nc_p else None,
               "flight_ref": float(np.mean(np.array(roll.nc_r) == 0)) if roll.nc_r else None,
               "logstd": float(actor.log_std.mean())}
        logs.append(rec)
        if it % 5 == 0:
            print("  ncon pol %.2f ref %.2f | flight pol %.0f%% ref %.0f%%" % (
                rec["ncon_pol"] or -1, rec["ncon_ref"] or -1, 100 * (rec["flight_pol"] or 0), 100 * (rec["flight_ref"] or 0)), flush=True)
            print("it %3d step %6d rew %.4f±%.3f kl %.4f clip %.3f ent %.1f vl %.3f lr %.1e surv %.1f t %.0fs" % (
                start_iter + it, gstep, rec["rew_mean"], rec["rew_std"], mkl, mkf, ment, rec["v_loss"], args.lr,
                rec["ep_surv"] or -1, time.time() - t0), flush=True)
        _payload = {"state_dict": actor.state_dict(), "critic": critic.state_dict(), "opt": opt.state_dict(),
                    "obs_dim": ck["obs_dim"], "act_dim": ck["act_dim"], "hidden": ck["hidden"],
                    "log_std": actor.log_std.detach().numpy().tolist(), "iter": start_iter + it + 1, "global_step": gstep,
                    "kl": mkl, "clip_frac": mkf, "lr": args.lr,
                    "note": "PPO: DeepMimic reward + curriculum + adaptive-KL"}
        torch.save(_payload, args.out)                      # последний (каждый шаг цикла)
        if gstep % 100000 < args.rollout:                   # каждые ~100k
            _ck = args.out.replace(".pt", "_ck%dk.pt" % (gstep // 1000))
            torch.save(_payload, _ck)
        if mkl < 1.5 * args.desired_kl and mkf < 0.30:      # safe-checkpoint
            torch.save(_payload, args.out.replace(".pt", "_safe.pt"))
        if slices and gstep >= slices[0]:
            ev = evaluate(env, actor, rows_all, ["LAFAN1/walk1_subject1", "CMU_MoCap/002/02_01",
                                                  "BandaiNamco/Bandai-Namco-Research-Motiondataset-1/data/dataset-1_walk_normal_001",
                                                  "SomaUniform/210531/jump_and_land_heavy_001/A001"], seconds=5.0)
            ev.append({"steps": gstep, "rew": rec["rew_mean"], "kl": mkl})
            evlog.append(ev)
            slices.pop(0)
            json.dump(evlog, open(os.path.join(BC, "ppo_v2_slices.json"), "w"), indent=1)
            json.dump(logs, open(os.path.join(BC, "ppo_v2_log.json"), "w"), indent=1)
            print("  EVAL@%d: " % gstep + "; ".join("%s %.2f/%.3f" % (e["clip"].split("/")[-1][:10], e["survived_s"], e["mpjpe"]) for e in ev if "clip" in e), flush=True)
    json.dump(logs, open(os.path.join(BC, "ppo_v2_log.json"), "w"), indent=1)
    print("done")


if __name__ == "__main__":
    main()
