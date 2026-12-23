"""bc_warmstart.py — BC warm-start: supervised imitation по 48 референсным углам (v4, foot-normalized).

Данные: Data/dataset_v4 (npz) + splits (train/val), датасеты LAFAN1, CMU_MoCap, BandaiNamco, SomaUniform
(100STYLE исключён: orientation-гейт FAIL). Для каждого кадра: obs = track_env.obs() при qpos=ref,
action = A[t] (48 целевых углов, клип в лимиты).

Политика: MLP 206 -> 256 -> 256 -> 48 (tanh), выход = целевые углы (масштаб на полуширину лимитов).
Loss: MSE на углах. Конфиг и чекпоинт — `Data/bc/bc_policy.pt`, `bc_log.json`.
"""
import argparse, csv, json, os, sys, time
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
from track_env import RoxyTrackEnv  # noqa: E402

import torch
import torch.nn as nn

V4 = os.path.join(ROOT, "Data", "dataset_v4")
EXCL = {"100STYLE"}


def load_manifest():
    rows = list(csv.DictReader(open(os.path.join(V4, "dataset_manifest.csv"), encoding="utf-8")))
    return [r for r in rows if r["dataset"] not in EXCL]


class Policy(nn.Module):
    def __init__(self, obs_dim, act_dim, hidden=256):
        super().__init__()
        self.net = nn.Sequential(nn.Linear(obs_dim, hidden), nn.Tanh(), nn.Linear(hidden, hidden), nn.Tanh(),
                                 nn.Linear(hidden, act_dim))

    def forward(self, x):
        return self.net(x)


def make_sample(env, row, rng, frames_per_clip=4):
    d = env.load_npz(row["npz"])
    env.clip = d; env.Q = d["Q"]; env.A = d["A"]; env.T = d["T"]
    T = d["T"]
    fr = rng.integers(0, max(1, T - 2), size=frames_per_clip)
    xs = []; ys = []
    for f in fr:
        env.frame = int(f)
        env.mj.mj_resetData(env.m, env.d)
        env.d.qpos[:] = env.Q[int(f)]
        env.d.qvel[:] = 0
        env.mj.mj_forward(env.m, env.d)
        env.d.qpos[1] -= env._min_sole_y()
        env.mj.mj_forward(env.m, env.d)
        env.ep_steps = 0
        xs.append(env.obs())
        ys.append(env.A[int(f)])
    return np.array(xs, dtype=np.float32), np.array(ys, dtype=np.float32)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--steps", type=int, default=3000)
    ap.add_argument("--batch", type=int, default=64)
    ap.add_argument("--lr", type=float, default=1e-3)
    ap.add_argument("--frames", type=int, default=4)
    ap.add_argument("--seed", type=int, default=0)
    args = ap.parse_args()
    torch.manual_seed(args.seed); np.random.seed(args.seed)
    rng = np.random.default_rng(args.seed)
    env = RoxyTrackEnv()
    rows = load_manifest()
    rows_tr = [r for r in rows if r["split"] == "train"]
    rows_va = [r for r in rows if r["split"] == "val"]
    print("train clips", len(rows_tr), "val clips", len(rows_va), "obs_dim", env.obs_dim, flush=True)
    pol = Policy(env.obs_dim, env.nu)
    opt = torch.optim.Adam(pol.parameters(), lr=args.lr)

    def sample_batch(rows, bs):
        X = []; Y = []
        for _ in range(bs):
            r = rows[int(rng.integers(0, len(rows)))]
            x, y = make_sample(env, r, rng, args.frames)
            X.append(x); Y.append(y)
        return np.concatenate(X), np.concatenate(Y)

    t0 = time.time(); log = []
    for step in range(args.steps):
        x, y = sample_batch(rows_tr, args.batch)
        xb = torch.from_numpy(x); yb = torch.from_numpy(y)
        pred = pol(xb)
        loss = ((pred - yb) ** 2).mean()
        opt.zero_grad(); loss.backward(); opt.step()
        if step % 200 == 0:
            log.append({"step": step, "loss": float(loss.item()), "t": round(time.time() - t0, 1)})
            print("step", step, "loss", round(float(loss.item()), 5), "t", round(time.time() - t0, 1), flush=True)
    # validation: MSE on val clips (маленькая выборка)
    vl = []
    for k in range(20):
        r = rows_va[int(rng.integers(0, len(rows_va)))]
        x, y = make_sample(env, r, rng, 4)
        with torch.no_grad():
            vl.append(float(((pol(torch.from_numpy(x)) - torch.from_numpy(y)) ** 2).mean().item()))
    print("val MSE", round(float(np.mean(vl)), 5), "val RMSE(rad)", round(float(np.sqrt(np.mean(vl))), 4), flush=True)
    os.makedirs(os.path.join(ROOT, "Data", "bc"), exist_ok=True)
    torch.save({"state_dict": pol.state_dict(), "obs_dim": env.obs_dim, "act_dim": env.nu,
                "hidden": 256, "val_mse": float(np.mean(vl)), "log": log,
                "note": "BC warm-start v4 (foot-normalized), 100STYLE excluded"},
               os.path.join(ROOT, "Data", "bc", "bc_policy.pt"))
    json.dump({"val_mse": float(np.mean(vl)), "val_rmse_rad": float(np.sqrt(np.mean(vl))), "log": log},
              open(os.path.join(ROOT, "Data", "bc", "bc_log.json"), "w"), indent=1)
    print("saved", os.path.join(ROOT, "Data", "bc", "bc_policy.pt"))


if __name__ == "__main__":
    main()
