"""dagger_lite.py — DAgger-lite для BC: BC катает в физике, собирает (obs, ref_action@t+1) с своих состояний,
добавляет к датасету и дообучает. 2-3 итерации. Цель: BC >= PD=ref (walk1 >= 2-3 с).
"""
import argparse, csv, json, os, sys, time
import numpy as np
import torch

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
sys.path.insert(0, HERE)
from track_env import RoxyTrackEnv, bad_clip_ids  # noqa: E402
from bc_train_fast import Policy  # noqa: E402

V4 = os.path.join(ROOT, "Data", "dataset_v4")
BC = os.path.join(ROOT, "Data", "bc")
EXCL = {"100STYLE"}


def make_env():
    return RoxyTrackEnv()


def rollout_policy(env, pol, rows, rng, n_ep=30, max_steps=150, mpjpe_term=0.5):
    X = []; Y = []
    for e in range(n_ep):
        r = rows[int(rng.integers(0, len(rows)))]
        env._cache.clear(); env.set_clip(r["npz"])
        f0 = int(rng.integers(0, max(1, env.T - 2)))
        env.reset(frame=f0)
        for k in range(max_steps):
            obs = env.obs()
            with torch.no_grad():
                a = pol(torch.as_tensor(obs[None], dtype=torch.float32)).numpy()[0]
            a = np.clip(a, env.lo, env.hi)
            t_next = min(env.frame + 1, env.T - 1)
            X.append(obs); Y.append(env.A[t_next])
            env.step(a)
            pos, q, _, _ = env.model_state(); rp, _, _, _ = env.ref_state(min(env.frame, env.T - 1))
            if float(np.linalg.norm(pos - rp, axis=1).mean()) > mpjpe_term or env.d.qpos[1] < 0.6:
                break
    return np.asarray(X, dtype=np.float32), np.asarray(Y, dtype=np.float32)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--iters", type=int, default=2)
    ap.add_argument("--episodes", type=int, default=40)
    ap.add_argument("--steps", type=int, default=4000)
    ap.add_argument("--seed", type=int, default=0)
    args = ap.parse_args()
    torch.manual_seed(args.seed); np.random.seed(args.seed)
    rng = np.random.default_rng(args.seed)
    env = make_env()
    bad = bad_clip_ids()
    rows = [r for r in csv.DictReader(open(os.path.join(V4, "dataset_manifest.csv"), encoding="utf-8"))
            if r["dataset"] not in EXCL and r["split"] == "train" and r["clip_id"] not in bad]
    base = np.load(os.path.join(BC, "cache_train.npz"))
    Xall = torch.from_numpy(base["X"]); Yall = torch.from_numpy(base["Y"])
    ck = torch.load(os.path.join(BC, "bc_policy.pt"), weights_only=False)
    pol = Policy(ck["obs_dim"], ck["act_dim"], ck["hidden"]); pol.load_state_dict(ck["state_dict"])
    for it in range(args.iters):
        t0 = time.time()
        Xn, Yn = rollout_policy(env, pol, rows, rng, n_ep=args.episodes)
        print("iter", it, "collected", Xn.shape, "t %.0fs" % (time.time() - t0), flush=True)
        Xall = torch.cat([Xall, torch.from_numpy(Xn)], 0); Yall = torch.cat([Yall, torch.from_numpy(Yn)], 0)
        # переобучение: continue from текущих весов, mean/std по всему датасету
        with torch.no_grad():
            pol.mean.copy_(Xall.mean(0)); pol.std.copy_(Xall.std(0).clamp_min(1e-3))
        opt = torch.optim.Adam(pol.parameters(), lr=1e-3)
        n = Xall.shape[0]
        for st in range(args.steps):
            idx = torch.randint(0, n, (128,))
            loss = ((pol(Xall[idx]) - Yall[idx]) ** 2).mean()
            opt.zero_grad(); loss.backward(); opt.step()
        print("iter", it, "retrained loss %.5f" % float(loss.item()), flush=True)
    torch.save({"state_dict": pol.state_dict(), "obs_dim": ck["obs_dim"], "act_dim": ck["act_dim"], "hidden": ck["hidden"],
                "val_mse": None, "note": "BC + DAgger-lite (%d iters, %d episodes)" % (args.iters, args.episodes)},
               os.path.join(BC, "bc_policy.pt"))
    np.savez_compressed(os.path.join(BC, "cache_train.npz"), X=Xall.numpy(), Y=Yall.numpy())
    print("saved bc_policy.pt with DAgger samples; total", Xall.shape)


if __name__ == "__main__":
    main()
