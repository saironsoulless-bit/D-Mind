"""bc_cache.py — кэш обучающих пар для BC: obs(206) + action(48) из dataset_v4.

Один раз грузит N клипов, берёт M кадров на клип, считает obs через track_env (как в env.reset) и
складывает в Data/bc/cache.npz. Дальше bc_train_fast.py учит по кэшу (без I/O на батч).
"""
import argparse, csv, json, os, sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
from track_env import RoxyTrackEnv, bad_clip_ids  # noqa: E402

V4 = os.path.join(ROOT, "Data", "dataset_v4")
EXCL = {"100STYLE"}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--clips", type=int, default=300)
    ap.add_argument("--frames", type=int, default=40)
    ap.add_argument("--split", default="train")
    ap.add_argument("--seed", type=int, default=0)
    args = ap.parse_args()
    rng = np.random.default_rng(args.seed)
    bad = bad_clip_ids()
    rows = [r for r in csv.DictReader(open(os.path.join(V4, "dataset_manifest.csv"), encoding="utf-8"))
            if r["dataset"] not in EXCL and r["split"] == args.split and r["clip_id"] not in bad]
    idx = rng.choice(len(rows), size=min(args.clips, len(rows)), replace=False)
    env = RoxyTrackEnv()
    X = []; Y = []; meta = []
    for n, k in enumerate(idx):
        row = rows[int(k)]
        try:
            env._cache.clear(); env.set_clip(row["npz"])
        except Exception:
            continue
        T = env.T
        if T < 3: continue
        fr = rng.integers(0, T - 1, size=min(args.frames, T))
        for f in fr:
            env.frame = int(f)
            env.mj.mj_resetData(env.m, env.d)
            env.d.qpos[:] = env.Q[int(f)]
            env.d.qvel[:] = 0.0
            # референсные скорости: root из _ref_root, суставы — конечная разность A
            _rp0, _rv0, _rq0 = env._ref_root(int(f))
            env.d.qvel[0:6] = _rv0
            f2 = min(int(f) + 1, T - 1); f1 = max(int(f) - 1, 0)
            if f2 > f1:
                env.d.qvel[env.dadr] = (env.A[f2] - env.A[f1]) / ((f2 - f1) / 30.0)
            env.mj.mj_forward(env.m, env.d)
            env.d.qpos[1] -= env._min_sole_y()
            env.mj.mj_forward(env.m, env.d)
            X.append(env.obs()); Y.append(env.A[int(f)])
        meta.append({"npz": row["npz"], "dataset": row["dataset"], "frames": int(len(fr))})
        if n % 25 == 0:
            print("clips", n, "samples", len(X), flush=True)
    X = np.asarray(X, dtype=np.float32); Y = np.asarray(Y, dtype=np.float32)
    os.makedirs(os.path.join(ROOT, "Data", "bc"), exist_ok=True)
    out = os.path.join(ROOT, "Data", "bc", "cache_%s.npz" % args.split)
    np.savez_compressed(out, X=X, Y=Y)
    json.dump({"clips": len(meta), "samples": int(len(X)), "split": args.split},
              open(os.path.join(ROOT, "Data", "bc", "cache_%s.json" % args.split), "w"), indent=1)
    print("saved", out, X.shape, Y.shape)


if __name__ == "__main__":
    main()
