"""balance_only.py — тест «может ли Roxy балансировать вообще» (без tracking).

Reward: только alive + tilt + CoM(root-relative). Никакого pose/vel/ee/root/contact/flight.
Среда: синтетический стоячий клип (rest-поза, 150 кадров), старт с нуля (случайная политика),
малые толчки по root, терминация: h<0.6 или tilt>60° или 150 шагов.
Метрика: survival на 4 клипах + static rest-hold (та же политика в физике).
"""
import argparse, json, os, sys, time
import numpy as np
import torch
import torch.nn as nn

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from track_env import RoxyTrackEnv  # noqa: E402
from roxy_model import NAMES  # noqa: E402
from ppo_track2 import Critic, torso_up_y  # noqa: E402
from bc_train_fast import Policy  # noqa: E402

ROOT = os.path.dirname(HERE)
BC = os.path.join(ROOT, "Data", "bc")
STAND = os.path.join(BC, "stand_clip.npz")
CLIPS = ["LAFAN1/walk1_subject1", "CMU_MoCap/002/02_01",
         "BandaiNamco/Bandai-Namco-Research-Motiondataset-1/data/dataset-1_walk_normal_001",
         "SomaUniform/210531/jump_and_land_heavy_001/A001"]

W_ALIVE, W_TILT, W_COM = 1.0, 0.3, 0.3
W_JERK = 0.01
SIG_COM = 0.15


class BalanceRoll:
    def __init__(self, env, rng, max_steps=150, push=6.0, push_prob=0.03):
        self.env = env; self.rng = rng; self.max_steps = max_steps
        self.push = push; self.push_prob = push_prob
        self.ep_lens = []

    def start(self):
        env = self.env
        env._cache.clear(); env.set_clip(STAND)
        env.reset(frame=0)
        self.steps = 0; self.prev_a = None; self.obs = env.obs()
        self.ref_com = env.d.subtree_com[1].copy()
        return self.obs

    def step(self, a):
        env = self.env; m = env.m
        if self.rng.random() < self.push_prob:
            j = self.rng.uniform(-1, 1, 2) * self.push
            env.d.qvel[0] += j[0] / 96.74; env.d.qvel[2] += j[1] / 96.74
        prev = self.prev_a if self.prev_a is not None else np.zeros(48)
        env.step(a); self.steps += 1
        self.prev_a = np.asarray(a, float).copy()
        h = float(env.d.qpos[1])
        pos, quat, tilt, fy = env.model_state()
        up = torso_up_y(quat)
        com = env.d.subtree_com[1]
        com_err = com - (env.d.qpos[0:3] + (self.ref_com - m.qpos0[0:3]))
        r_alive = 1.0 if (h >= 0.6 and up >= 0.5) else 0.0
        r_tilt = max(0.0, 1.0 - abs(np.degrees(np.arccos(np.clip(up, -1, 1)))) / 60.0)
        r_com = float(np.exp(-float(com_err[[0, 2]] @ com_err[[0, 2]]) / (2 * SIG_COM ** 2)))
        jerk = float(np.mean((np.asarray(a, float) - prev) ** 2))
        rew = W_ALIVE * r_alive + W_TILT * r_tilt * r_alive + W_COM * r_com * r_alive - W_JERK * jerk
        term = (h < 0.6) or (up < 0.5)
        trunc = (not term) and (self.steps >= self.max_steps)
        self.obs = env.obs()
        return self.obs, float(rew), term, trunc


def eval_standing(env, actor, rows, n_ep=25):
    res = {}
    rng = np.random.default_rng(7)
    # отдельно: статическая rest-стойка
    env._cache.clear(); env.set_clip(STAND)
    sv = []
    for e in range(n_ep):
        env.reset(frame=0)
        for k in range(150):
            with torch.no_grad():
                a = actor(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
            env.step(np.clip(a, env.lo, env.hi))
            if env.d.qpos[1] < 0.6: break
        sv.append(k / 30.0)
    res["STAND_rest"] = {"surv_mean": float(np.mean(sv)), "surv_std": float(np.std(sv))}
    for pref in CLIPS:
        cand = [r for r in rows if r["clip_id"].startswith(pref)]
        if not cand: continue
        env._cache.clear(); env.set_clip(cand[0]["npz"]); T = env.T
        sv = []
        for e in range(n_ep):
            env.reset(frame=int(rng.integers(0, max(1, T - 2))))
            for k in range(150):
                with torch.no_grad():
                    a = actor(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
                env.step(np.clip(a, env.lo, env.hi))
                if env.d.qpos[1] < 0.6: break
            sv.append(k / 30.0)
        res[pref.split("/")[-1][:22]] = {"surv_mean": float(np.mean(sv)), "surv_std": float(np.std(sv))}
    return res


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--steps", type=int, default=300000)
    ap.add_argument("--rollout", type=int, default=2048)
    ap.add_argument("--epochs", type=int, default=4)
    ap.add_argument("--minibatch", type=int, default=256)
    ap.add_argument("--lr", type=float, default=3e-4)
    ap.add_argument("--ent", type=float, default=0.01)
    ap.add_argument("--seed", type=int, default=0)
    ap.add_argument("--sigma", type=float, default=0.03)
    ap.add_argument("--kl_target", type=float, default=0.02)
    ap.add_argument("--reflex_scale", type=float, default=0.3)
    ap.add_argument("--out", default=os.path.join(BC, "balance_only.pt"))
    args = ap.parse_args()
    torch.manual_seed(args.seed); np.random.seed(args.seed)
    rng = np.random.default_rng(args.seed)
    env = RoxyTrackEnv()
    if args.reflex_scale > 0:
        _r = env.ensure_reflex(True, True)
        _r.spring *= args.reflex_scale; _r.damper *= args.reflex_scale; _r.vest_k *= args.reflex_scale
    rows = []
    import csv
    man = os.path.join(ROOT, "Data", "dataset_v4", "dataset_manifest.csv")
    for r in csv.DictReader(open(man, encoding="utf-8")):
        if r["dataset"] != "100STYLE": rows.append(r)
    obs_dim = env.obs_dim; act_dim = env.nu
    actor = Policy(obs_dim, act_dim, 256)
    with torch.no_grad():
        actor.mean.zero_(); actor.std.fill_(1.0)
    # ВЫХОД = НУЛИ (старт = стоять прямо: ctrl=0 == rest pose), не BC
    with torch.no_grad():
        actor.net[-1].weight.zero_(); actor.net[-1].bias.zero_()
    actor.log_std = nn.Parameter(torch.full((act_dim,), float(np.log(args.sigma))))
    critic = Critic(obs_dim)
    opt = torch.optim.Adam(list(actor.parameters()) + list(critic.parameters()), lr=args.lr)
    roll = BalanceRoll(env, rng)
    obs = roll.start()
    rs_mean, rs_var, rs_n = 0.0, 1.0, 0
    t0 = time.time(); n_iter = args.steps // args.rollout
    logs = []
    for it in range(n_iter):
        OB = []; AC = []; LP = []; RW = []; TERM = []; TRUNC = []; VA = []
        ep_lens = []
        for st in range(args.rollout):
            ob = torch.as_tensor(roll.obs[None], dtype=torch.float32)
            with torch.no_grad():
                mu = actor(ob); sd = actor.log_std.exp()
                dist = torch.distributions.Normal(mu, sd)
                a = dist.sample(); v = critic(ob)
            a_np = np.clip(a.numpy()[0], env.lo, env.hi)
            with torch.no_grad():
                lp = torch.distributions.Normal(mu, sd).log_prob(torch.as_tensor(a_np[None], dtype=torch.float32)).sum(-1)
            nobs, rew, term, trunc = roll.step(a_np)
            rs_n += 1
            if rs_n == 1: rs_mean = rew; rs_var = 1.0
            else:
                d = rew - rs_mean; rs_mean += d / rs_n
                rs_var = (1 - 1.0 / rs_n) * rs_var + d * (rew - rs_mean)
            OB.append(ob.numpy()[0]); AC.append(a_np.copy()); LP.append(float(lp))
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
            if TERM[i]: nv = 0.0      # терминация (падение) — без bootstrap
            # truncated (таймаут 5 с) → bootstrap от V(s') остаётся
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
                    lr_ = nl - old
                    kl = float(((ratio - 1) - lr_).mean())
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
        rec = {"it": it, "step": (it + 1) * args.rollout, "rew": float(RW.mean()), "surv_s": surv_s,
               "n_ep": len(ep_lens), "risk": float(torch.distributions.Normal(mu, actor.log_std.exp()).entropy().sum(-1).mean())}
        logs.append(rec)
        if it % 10 == 0:
            print("it %3d step %6d rew %.3f surv %.2f s (ep=%d) t %.0fs" % (it, rec["step"], rec["rew"], surv_s, len(ep_lens), time.time() - t0), flush=True)
        torch.save({"state_dict": actor.state_dict(), "obs_dim": obs_dim, "act_dim": act_dim, "hidden": 256,
                    "note": "balance-pretrain: zero-init output, sigma small, reward alive+tilt+CoM+jerk, reflexes 0.30x", "iter": it + 1,
                    "global_step": (it + 1) * args.rollout}, args.out)
        if it % 25 == 24:
            torch.save({"state_dict": actor.state_dict(), "obs_dim": obs_dim, "act_dim": act_dim, "hidden": 256,
                        "note": "balance-pretrain ck", "iter": it + 1,
                        "global_step": (it + 1) * args.rollout}, args.out.replace(".pt", "_ck.pt"))
        if it % 50 == 49:
            ev = eval_standing(env, actor, rows, 25)
            print("   EVAL standing:", json.dumps({k: round(v["surv_mean"], 2) for k, v in ev.items()}), flush=True)
            json.dump({"eval": ev, "log": logs}, open(os.path.join(BC, "balance_only_eval.json"), "w"), indent=1)
    print("done. final eval:")
    ev = eval_standing(env, actor, rows, 25)
    print(json.dumps(ev, ensure_ascii=False))
    json.dump({"eval": ev, "log": logs}, open(os.path.join(BC, "balance_only_eval.json"), "w"), indent=1)


if __name__ == "__main__":
    main()
