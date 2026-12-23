"""ppo_track.py — PPO от BC-политики (motion tracking, DeepMimic-стиль).

Актор = BC-сеть (206→256→256→48, с mean/std), + learnable log_std.
Критик = MLP 206→256→256→1.
Reward: reward_track (exp pos/rot, alive, tilt, foot, jerk), толчки с первого дня (малые),
терминация при падении (height<0.30), эпизод до 150 шагов (5 с) или конца клипа.
"""
import argparse, csv, json, os, sys, time
import numpy as np
import torch
import torch.nn as nn

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
sys.path.insert(0, HERE)
from track_env import RoxyTrackEnv, bad_clip_ids  # noqa: E402
from roxy_model import NAMES  # noqa: E402
import reward_track as RT  # noqa: E402
from bc_train_fast import Policy  # noqa: E402

V4 = os.path.join(ROOT, "Data", "dataset_v4")
BC = os.path.join(ROOT, "Data", "bc")
EXCL = {"100STYLE"}
args_mpjpe_term = 0.80   # м (поднято с 0.5, чтобы не обрезать эпизод раньше времени)
args_h_term = 0.60       # м (высота таза)


class Critic(nn.Module):
    def __init__(self, obs_dim, hidden=256):
        super().__init__()
        self.register_buffer("mean", torch.zeros(obs_dim))
        self.register_buffer("std", torch.ones(obs_dim))
        self.net = nn.Sequential(nn.Linear(obs_dim, hidden), nn.Tanh(), nn.Linear(hidden, hidden), nn.Tanh(), nn.Linear(hidden, 1))

    def forward(self, x):
        return self.net((x - self.mean) / self.std).squeeze(-1)


def make_env():
    return RoxyTrackEnv()


class Rollout:
    def __init__(self, env, rows, rng, push_prob=0.02, push_max=8.0, max_steps=150):
        self.env = env; self.rows = rows; self.rng = rng
        self.push_prob = push_prob; self.push_max = push_max; self.max_steps = max_steps
        self.clip_row = None; self.t = 0; self.steps = 0

    def start_episode(self):
        r = self.rows[int(self.rng.integers(0, len(self.rows)))]
        self.env._cache.clear(); self.env.set_clip(r["npz"])
        f0 = int(self.rng.integers(0, max(1, self.env.T - 2)))
        self.env.reset(frame=f0)
        self.env._cache.clear() if False else None
        self.t0 = self.env.frame
        self.steps = 0
        self.clip_row = r
        self.obs = self.env.obs()
        return self.obs

    def step(self, action):
        env = self.env
        # толчок (малый) на root — горизонтальный импульс
        if self.rng.random() < self.push_prob:
            j = self.rng.uniform(-1, 1, size=2) * self.push_max
            env.d.qvel[0] += j[0] / 96.74
            env.d.qvel[2] += j[1] / 96.74
        env.step(action)
        self.steps += 1
        t = min(env.frame, env.T - 1)
        pos, quat, tilt, fy = env.model_state()
        rpos, rquat, rtilt, rfy = env.ref_state(t)
        prev_a = getattr(self, "prev_action", np.zeros(48))
        # скорости корня: модель vs эталон (эталон — конечная разность Q_ref по кадрам, 30 Гц)
        mv = np.concatenate([env.d.qvel[0:3], env.d.qvel[3:6]])
        mroot = env.d.qpos[0:3].copy()
        rroot_pos, rroot_vel, _rq1 = env._ref_root(t)
        t2 = min(max(t + 1, 0), env.T - 1); t1 = max(t - 1, 0)
        if t2 > t1:
            dq = env.Q[t2] - env.Q[t1]
            dtt = (t2 - t1) / 30.0
            rv = np.zeros(6)
            rv[0:3] = dq[0:3] / max(dtt, 1e-6)
            wq1 = env.Q[t1][3:7]; wq2 = env.Q[t2][3:7]
            # wxyz: dq_q = wq2 * conj(wq1)
            ax, ay, az, aw = wq1
            cx, cy, cz, cw = -ax, -ay, -az, aw
            bx, by, bz, bw = wq2
            qx = bw * cx + bx * cw + by * cz - bz * cy
            qy = bw * cy - bx * cz + by * cw + bz * cx
            qz = bw * cz + bx * cy - by * cx + bz * cw
            qw = bw * cw - bx * cx - by * cy - bz * cz
            if qw < 0: qx, qy, qz, qw = -qx, -qy, -qz, -qw
            vn = (qx * qx + qy * qy + qz * qz) ** 0.5
            ang = 2 * np.arctan2(vn, qw)
            if vn > 1e-9:
                rv[3:6] = np.array([qx, qy, qz]) / vn * (ang / max(dtt, 1e-6))
        else:
            rv = np.zeros(6)
        c = RT.components(pos, rpos, quat, rquat, tilt,
                          np.array([fy[0] - rfy[0], fy[1] - rfy[1]]), action, prev_a,
                          root_vel=mv, ref_root_vel=rv, alive=float(env.d.qpos[1]) >= 0.30,
                          root_pos=mroot, ref_root_pos=rroot_pos)
        rew = RT.total(c)
        # награда за горизонтальную скорость относительно референса (мягко)
        fell = float(env.d.qpos[1]) < 0.30
        # терминация по качеству трекинга: ушли от референса — эпизод окончен (запрет «читерства»)
        bad_track = c["e_pos"] > args_mpjpe_term
        low = float(env.d.qpos[1]) < args_h_term
        done = fell or bad_track or low or env.frame >= env.T - 1 or self.steps >= self.max_steps
        self.prev_action = np.asarray(action, float).copy()
        self.obs = env.obs()
        return self.obs, float(rew), done, c


def evaluate(env, actor, rows, clip_prefixes, seconds=5.0, frame0=0, seed=0):
    out = []
    rng = np.random.default_rng(seed)
    for pref in clip_prefixes:
        cand = [r for r in rows if r["clip_id"].startswith(pref)]
        if not cand: continue
        r = cand[0]
        env._cache.clear(); env.set_clip(r["npz"]); env.reset(frame=min(frame0, env.T - 2))
        steps = int(seconds * 30); mp = []; hs = []
        for k in range(steps):
            with torch.no_grad():
                obs = torch.as_tensor(env.obs()[None], dtype=torch.float32)
                m = actor(obs)
                a = torch.clamp(m, -10, 10).numpy()[0]
            env.step(a)
            t = min(env.frame, env.T - 1)
            pos, quat, tilt, fy = env.model_state(); rpos, rquat, rtilt, rfy = env.ref_state(t)
            mp.append(float(np.linalg.norm(pos - rpos, axis=1).mean())); hs.append(float(env.d.qpos[1]))
            if hs[-1] < 0.60 or mp[-1] > 0.80 or env.frame >= env.T - 1: break
        out.append({"clip": pref, "survived_s": len(mp) / 30.0, "mpjpe": float(np.mean(mp)), "h_min": float(min(hs))})
    return out


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--steps", type=int, default=200000)
    ap.add_argument("--rollout", type=int, default=2048)
    ap.add_argument("--epochs", type=int, default=4)
    ap.add_argument("--minibatch", type=int, default=256)
    ap.add_argument("--lr", type=float, default=2e-4)
    ap.add_argument("--clip", type=float, default=0.2)
    ap.add_argument("--gamma", type=float, default=0.99)
    ap.add_argument("--lam", type=float, default=0.95)
    ap.add_argument("--ent", type=float, default=0.001)
    ap.add_argument("--push", type=float, default=8.0)
    ap.add_argument("--seed", type=int, default=0)
    ap.add_argument("--init", default=os.path.join(BC, "bc_policy.pt"))
    ap.add_argument("--resume", default="")
    ap.add_argument("--out", default=os.path.join(BC, "ppo_policy.pt"))
    args = ap.parse_args()
    torch.manual_seed(args.seed); np.random.seed(args.seed)
    rng = np.random.default_rng(args.seed)

    env = make_env()
    _bad = bad_clip_ids()
    rows = [r for r in csv.DictReader(open(os.path.join(V4, "dataset_manifest.csv"), encoding="utf-8"))
            if r["dataset"] not in EXCL and r["split"] == "train" and r["clip_id"] not in _bad]
    rows_all = [r for r in csv.DictReader(open(os.path.join(V4, "dataset_manifest.csv"), encoding="utf-8"))
                if r["dataset"] not in EXCL and r["clip_id"] not in _bad]
    rows_val = [r for r in rows_all if r["split"] == "val"]

    if args.resume:
        ck = torch.load(args.resume, weights_only=False)
        actor = Policy(ck["obs_dim"], ck["act_dim"], ck["hidden"])
        actor.log_std = nn.Parameter(torch.full((ck["act_dim"],), -1.8))
        sd = dict(ck["state_dict"])
        actor.load_state_dict(sd)
        try:
            if "log_std" in ck:
                actor.log_std.data.copy_(torch.tensor(ck["log_std"], dtype=torch.float32))
        except Exception:
            pass
        start_iter = int(ck.get("iter", 0))
        print("resume from", args.resume, "iter", start_iter, flush=True)
    else:
        ck = torch.load(args.init, weights_only=False)
        actor = Policy(ck["obs_dim"], ck["act_dim"], ck["hidden"]); actor.load_state_dict(ck["state_dict"])
        actor.log_std = nn.Parameter(torch.full((ck["act_dim"],), -1.8))
        start_iter = 0
    critic = Critic(ck["obs_dim"])
    critic.mean.copy_(actor.mean); critic.std.copy_(actor.std)
    if args.resume and "critic" in ck:
        try:
            critic.load_state_dict(ck["critic"]); print("resume: critic restored", flush=True)
        except Exception as e:
            print("resume: critic load failed", e, flush=True)
    opt = torch.optim.Adam(list(actor.parameters()) + list(critic.parameters()), lr=args.lr)
    if args.resume and "opt" in ck:
        try:
            opt.load_state_dict(ck["opt"]); print("resume: optimizer restored", flush=True)
        except Exception as e:
            print("resume: opt load failed", e, flush=True)

    roll = Rollout(env, rows, rng, push_prob=0.02, push_max=args.push, max_steps=150)
    roll.ep_lens = []
    obs = roll.start_episode()
    n_iter = args.steps // args.rollout
    t0 = time.time(); logs = []
    _base = start_iter * args.rollout
    slices = [_base + 50000, _base + 100000, _base + 200000, _base + 300000, _base + 400000]
    slices = [x for x in slices if x <= (start_iter + n_iter) * args.rollout]
    eval_log = []
    gate_pref = ["LAFAN1/walk1_subject1", "CMU_MoCap/002/02_01", "BandaiNamco/Bandai-Namco-Research-Motiondataset-1/data/dataset-1_walk_normal_001", "SomaUniform/210531/jump_and_land_heavy_001/A001"]
    for it in range(n_iter):
        OB = []; AC = []; LP = []; RW = []; DN = []; VA = []
        for st in range(args.rollout):
            ob = torch.as_tensor(roll.obs[None], dtype=torch.float32)
            with torch.no_grad():
                mu = actor(ob)
                std = actor.log_std.exp()
                dist = torch.distributions.Normal(mu, std)
                a = dist.sample()
                lp = dist.log_prob(a).sum(-1)
                v = critic(ob)
            a_raw = a.numpy()[0]
            prev = getattr(roll, "prev_action", None)
            if prev is None:
                a_np = np.clip(a_raw, env.lo, env.hi)
            else:
                a_np = np.clip(np.clip(a_raw, prev - 0.25, prev + 0.25), env.lo, env.hi)
            with torch.no_grad():
                _dist = torch.distributions.Normal(mu, actor.log_std.exp())
                lp = _dist.log_prob(torch.as_tensor(a_np[None], dtype=torch.float32)).sum(-1)
            nobs, rew, done, comps = roll.step(a_np)
            OB.append(ob.numpy()[0]); AC.append(a_np.copy()); LP.append(float(lp)); RW.append(rew)
            DN.append(done); VA.append(float(v))
            if done:
                roll.ep_lens.append(roll.steps)
                roll.start_episode()
        # bootstrap
        with torch.no_grad():
            last_v = float(critic(torch.as_tensor(roll.obs[None], dtype=torch.float32)))
        OB = np.asarray(OB, dtype=np.float32); AC = np.asarray(AC, dtype=np.float32)
        LP = np.asarray(LP); RW = np.asarray(RW); DN = np.asarray(DN); VA = np.asarray(VA)
        adv = np.zeros(args.rollout); gae = 0.0
        for i in reversed(range(args.rollout)):
            if i == args.rollout - 1:
                next_v = last_v
            else:
                next_v = VA[i + 1]
            if DN[i]: next_v = 0.0
            delta = RW[i] + args.gamma * next_v - VA[i]
            gae = delta + args.gamma * args.lam * (0.0 if DN[i] else gae)
            adv[i] = gae
        adv = (adv - adv.mean()) / (adv.std() + 1e-8)
        ret = adv + VA
        # PPO update
        idx = np.arange(args.rollout); stats = {}
        for ep in range(args.epochs):
            rng.shuffle(idx)
            for s in range(0, args.rollout, args.minibatch):
                mb = idx[s:s + args.minibatch]
                ob = torch.from_numpy(OB[mb]); ac = torch.from_numpy(AC[mb]); oldlp = torch.from_numpy(LP[mb])
                advb = torch.from_numpy(adv[mb]); retb = torch.from_numpy(ret[mb])
                mu = actor(ob); dist = torch.distributions.Normal(mu, actor.log_std.exp())
                newlp = dist.log_prob(ac).sum(-1)
                ratio = (newlp - oldlp).exp()
                surr1 = ratio * advb; surr2 = torch.clamp(ratio, 1 - args.clip, 1 + args.clip) * advb
                pi_loss = -torch.min(surr1, surr2).mean()
                v = critic(ob); v_loss = ((v - retb) ** 2).mean()
                ent = dist.entropy().sum(-1).mean()
                loss = pi_loss + 0.5 * v_loss - args.ent * ent
                opt.zero_grad(); loss.backward(); opt.step()
                stats = {"pi": float(pi_loss), "v": float(v_loss), "ent": float(ent)}
        # лог
        with torch.no_grad():
            ob = torch.from_numpy(OB[:256]); mu = actor(ob).numpy()
            err = float(np.abs(mu - AC[:256]).mean())
        logs.append({"it": it, "steps": (it + 1) * args.rollout, "rew": float(RW.mean()),
                     "surv": float(np.mean(roll.ep_lens[-20:])) if roll.ep_lens else float(roll.steps), **stats, "t": round(time.time() - t0, 1)})
        gstep = (start_iter + it + 1) * args.rollout
        print("it", it, "steps", gstep, "rew %.4f" % RW.mean(), "logstd %.3f" % float(actor.log_std.mean()),
              "t %.0fs" % (time.time() - t0), flush=True)
        if slices and gstep >= slices[0]:
            ev = evaluate(env, actor, rows_all, gate_pref, seconds=5.0)
            ev.append({"steps": gstep, "rew": float(RW.mean())})
            slices.pop(0)
            eval_log.append(ev); json.dump(eval_log, open(os.path.join(BC, "ppo_eval_slices.json"), "w"), indent=1)
            print("  EVAL@%d: " % gstep + "; ".join("%s surv %.2f mpjpe %.3f" % (e["clip"].split("/")[1][:12] if "clip" in e else "rew", e.get("survived_s", -1), e.get("mpjpe", -1)) for e in ev), flush=True)
        torch.save({"state_dict": actor.state_dict(), "critic": critic.state_dict(),
                    "opt": opt.state_dict(), "obs_dim": ck["obs_dim"], "act_dim": ck["act_dim"], "hidden": ck["hidden"],
                    "log_std": actor.log_std.detach().numpy().tolist(), "iter": start_iter + it + 1,
                    "global_step": gstep, "note": "PPO from BC (v4, 100STYLE excl)"}, args.out)
    json.dump(logs, open(os.path.join(BC, "ppo_log.json"), "w"), indent=1)
    # eval
    res = evaluate(env, actor, rows_all, ["LAFAN1/walk1_subject1", "CMU_MoCap/002/02_01",
                                          "BandaiNamco/Bandai-Namco-Research-Motiondataset-1/data/dataset-1_walk_normal_001",
                                          "SomaUniform/210531/jump_and_land_heavy_001/A001"], seconds=5.0)
    print("eval:", json.dumps(res, ensure_ascii=False)[:800])
    json.dump(res, open(os.path.join(BC, "ppo_eval.json"), "w"), indent=1)
    print("saved", args.out)


if __name__ == "__main__":
    main()
