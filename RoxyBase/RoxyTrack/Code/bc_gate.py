"""bc_gate.py — гейт BC: политика в физике идёт по референсу ≥1–2 с, MPJPE < 0.15 м.

Для клипов walk1 (LAFAN1), CMU 02_01, Bandai walk_normal: reset из референса, политика выдаёт
48 целевых углов каждый 30 Гц шаг; считаем MPJPE по 21 телу vs референс и время до падения.
"""
import csv, json, os, sys
import numpy as np
import torch

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
from track_env import RoxyTrackEnv  # noqa: E402
from roxy_model import NAMES  # noqa: E402
from bc_train_fast import Policy  # noqa: E402

V4 = os.path.join(ROOT, "Data", "dataset_v4")


def load_policy(path):
    ck = torch.load(path, weights_only=False)
    pol = Policy(ck["obs_dim"], ck["act_dim"], ck["hidden"])
    pol.load_state_dict(ck["state_dict"]); pol.eval()
    return pol


def run_episode(env, pol, npz, seconds=2.0, frame0=0, joystick=None):
    env._cache.clear()
    env.set_clip(npz)
    frame0 = min(frame0, max(0, env.T - 2))
    env.reset(frame=frame0)
    d = env.d; m = env.m
    bids = [m.body(n.replace(" ", "_")).id for n in NAMES]
    steps = int(seconds * 30)
    mpjpe = []; heights = []
    for k in range(steps):
        with torch.no_grad():
            obs = torch.from_numpy(env.obs()[None])
            a = pol(obs).numpy()[0]
        env.step(a)
        t = min(env.frame, env.T - 1)
        ref = np.asarray(env.clip["world_pos"][t])
        cur = d.xpos[bids]
        mpjpe.append(float(np.linalg.norm(cur - ref, axis=1).mean()))
        heights.append(float(d.qpos[1]))
        if d.qpos[1] < 0.3:
            break
    return {"steps": len(mpjpe), "seconds": len(mpjpe) / 30.0, "mpjpe_mean": float(np.mean(mpjpe)),
            "mpjpe_final": float(mpjpe[-1]), "h_min": float(min(heights)), "fell": bool(min(heights) < 0.3)}


def main():
    pol = load_policy(sys.argv[1] if len(sys.argv) > 1 else os.path.join(ROOT, "Data", "bc", "bc_policy.pt"))
    env = RoxyTrackEnv()
    man = list(csv.DictReader(open(os.path.join(V4, "dataset_manifest.csv"), encoding="utf-8")))
    picks = []
    for pref, tag in (("LAFAN1/walk1_subject1", "LAFAN1 walk1"), ("CMU_MoCap/002/02_01", "CMU 02_01"),
                      ("BandaiNamco/Bandai-Namco-Research-Motiondataset-1/data/dataset-1_walk_normal_001", "Bandai walk")):
        row = [r for r in man if r["clip_id"].startswith(pref)]
        if row: picks.append((tag, row[0]["npz"]))
    print("BC gate:")
    for tag, npz in picks:
        for f0 in (0, 60, 120):
            r = run_episode(env, pol, npz, seconds=2.0, frame0=f0)
            print("  %-14s f0=%3d  survived %.2f s  MPJPE mean %.3f m  fell=%s" % (tag, f0, r["seconds"], r["mpjpe_mean"], r["fell"]), flush=True)


if __name__ == "__main__":
    main()
