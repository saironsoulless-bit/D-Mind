"""bc_train_fast.py — быстрое BC-обучение по кэшу (cache_train.npz / cache_val.npz).

MLP 206→256→256→48, вход стандартизуется (mean/std в чекпоинте), выход — 48 целевых углов (rad).
"""
import argparse, json, os, sys, time
import numpy as np
import torch
import torch.nn as nn

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
BC = os.path.join(ROOT, "Data", "bc")


class Policy(nn.Module):
    def __init__(self, obs_dim, act_dim, hidden=256):
        super().__init__()
        self.obs_dim = obs_dim
        self.register_buffer("mean", torch.zeros(obs_dim))
        self.register_buffer("std", torch.ones(obs_dim))
        self.net = nn.Sequential(nn.Linear(obs_dim, hidden), nn.Tanh(), nn.Linear(hidden, hidden), nn.Tanh(),
                                 nn.Linear(hidden, act_dim))

    def forward(self, x):
        return self.net((x - self.mean) / self.std)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--steps", type=int, default=8000)
    ap.add_argument("--batch", type=int, default=128)
    ap.add_argument("--lr", type=float, default=1e-3)
    ap.add_argument("--seed", type=int, default=0)
    ap.add_argument("--hidden", type=int, default=256)
    args = ap.parse_args()
    torch.manual_seed(args.seed); np.random.seed(args.seed)
    tr = np.load(os.path.join(BC, "cache_train.npz")); va = np.load(os.path.join(BC, "cache_val.npz"))
    X = torch.from_numpy(tr["X"]); Y = torch.from_numpy(tr["Y"]); Xv = torch.from_numpy(va["X"]); Yv = torch.from_numpy(va["Y"])
    pol = Policy(X.shape[1], Y.shape[1], args.hidden)
    with torch.no_grad():
        pol.mean.copy_(X.mean(0)); pol.std.copy_(X.std(0).clamp_min(1e-4))
    opt = torch.optim.Adam(pol.parameters(), lr=args.lr)
    sched = torch.optim.lr_scheduler.CosineAnnealingLR(opt, T_max=args.steps)
    n = X.shape[0]
    t0 = time.time(); log = []
    for step in range(args.steps):
        idx = torch.randint(0, n, (args.batch,))
        pred = pol(X[idx]); loss = ((pred - Y[idx]) ** 2).mean()
        opt.zero_grad(); loss.backward(); opt.step(); sched.step()
        if step % 500 == 0:
            with torch.no_grad():
                vl = ((pol(Xv) - Yv) ** 2).mean().item()
            log.append({"step": step, "train": float(loss.item()), "val": float(vl), "t": round(time.time() - t0, 1)})
            print("step", step, "train", round(float(loss.item()), 5), "val", round(float(vl), 5), "t", round(time.time() - t0, 1), flush=True)
    with torch.no_grad():
        vl = float(((pol(Xv) - Yv) ** 2).mean().item())
        perdim = ((pol(Xv) - Yv) ** 2).mean(0).numpy()
    print("final val MSE %.5f RMSE rad %.4f" % (vl, vl ** 0.5), flush=True)
    torch.save({"state_dict": pol.state_dict(), "obs_dim": X.shape[1], "act_dim": Y.shape[1], "hidden": args.hidden,
                "val_mse": vl, "val_rmse_rad": vl ** 0.5, "log": log, "n_train": int(n),
                "note": "BC warm-start v4 (foot-normalized); 100STYLE excluded (orientation gate fail)"},
               os.path.join(BC, "bc_policy.pt"))
    json.dump({"val_mse": vl, "val_rmse_rad": vl ** 0.5, "per_dim_mse": perdim.tolist(), "log": log},
              open(os.path.join(BC, "bc_log.json"), "w"), indent=1)
    print("saved bc_policy.pt")


if __name__ == "__main__":
    main()
