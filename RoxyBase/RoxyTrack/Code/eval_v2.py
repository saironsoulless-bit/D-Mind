"""eval_v2.py — корректный eval: N эпизодов на клип (разные кадры старта), детерминированно (mean),
mean ± std по survive_s и MPJPE. ET тот же, что в train.

usage: python eval_v2.py <ckpt> [n_episodes] [ckpt2 ...]
"""
import csv, json, os, sys
import numpy as np
import torch

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from track_env import RoxyTrackEnv, bad_clip_ids  # noqa: E402
from roxy_model import NAMES  # noqa: E402
from ppo_track2 import Policy, torso_up_y, ET_IDX, ET_LINK, ET_TILT, ET_H  # noqa: E402

ROOT = os.path.dirname(HERE)
V4 = os.path.join(ROOT, "Data", "dataset_v4")
CLIPS = ["LAFAN1/walk1_subject1", "CMU_MoCap/002/02_01",
         "BandaiNamco/Bandai-Namco-Research-Motiondataset-1/data/dataset-1_walk_normal_001",
         "SomaUniform/210531/jump_and_land_heavy_001/A001"]


def load_policy(path):
    ck = torch.load(path, weights_only=False)
    pol = Policy(ck["obs_dim"], ck["act_dim"], ck["hidden"])
    sd = {k: v for k, v in ck["state_dict"].items() if k != "log_std"}
    pol.load_state_dict(sd)
    ls = ck.get("log_std")
    if ls is not None:
        pol.log_std = torch.nn.Parameter(torch.tensor(ls, dtype=torch.float32))
    pol.eval()
    return pol, int(ck.get("global_step", 0))


def run_episode(env, pol, npz, frame0, seconds=5.0):
    env._cache.clear(); env.set_clip(npz)
    frame0 = min(frame0, env.T - 2)
    env.reset(frame=frame0)
    mp = []; hs = []
    for k in range(int(seconds * 30)):
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi))
        t = min(env.frame, env.T - 1)
        pos, quat, tilt, fy = env.model_state(); rpos, rq, rt, rf = env.ref_state(t)
        mp.append(float(np.linalg.norm(pos - rpos, axis=1).mean())); hs.append(float(env.d.qpos[1]))
        d = float(np.linalg.norm(pos - rpos, axis=1)[ET_IDX].mean())
        if (hs[-1] < ET_H) or (mp[-1] > 0.80) or (d > ET_LINK) or (torso_up_y(quat) < ET_TILT) or env.frame >= env.T - 1:
            break
    return len(mp) / 30.0, float(np.mean(mp))


def main():
    ckpts = [a for a in sys.argv[1:] if a.endswith(".pt")]
    n_ep = int([a for a in sys.argv[1:] if a.isdigit()][0]) if any(a.isdigit() for a in sys.argv[1:]) else 25
    bad = bad_clip_ids()
    rows = [r for r in csv.DictReader(open(os.path.join(V4, "dataset_manifest.csv"), encoding="utf-8"))
            if r["dataset"] != "100STYLE" and r["clip_id"] not in bad]
    env = RoxyTrackEnv()
    out = {}
    for cp in ckpts:
        pol, gstep = load_policy(cp)
        rng = np.random.default_rng(7)
        res = {}
        for pref in CLIPS:
            cand = [r for r in rows if r["clip_id"].startswith(pref)]
            if not cand: continue
            npz = cand[0]["npz"]
            survs = []; mps = []
            for i in range(n_ep):
                f0 = int(rng.integers(0, max(1, env.load_npz(npz)["T"] - 2)))
                s, m = run_episode(env, pol, npz, f0)
                survs.append(s); mps.append(m)
            res[pref.split("/")[-1][:22]] = {"surv_mean": float(np.mean(survs)), "surv_std": float(np.std(survs)),
                                             "mpjpe_mean": float(np.mean(mps)), "mpjpe_std": float(np.std(mps)),
                                             "n": n_ep}
        out[os.path.basename(cp)] = {"gstep": gstep, "clips": res}
        print("== %s (step %d, %d эп.)" % (os.path.basename(cp), gstep, n_ep), flush=True)
        for k, v in res.items():
            print("   %-24s surv %5.2f ±%.2f s | MPJPE %.3f ±%.3f" % (k, v["surv_mean"], v["surv_std"], v["mpjpe_mean"], v["mpjpe_std"]), flush=True)
    json.dump(out, open(os.path.join(ROOT, "Data", "bc", "eval_v2.json"), "w"), indent=1)


if __name__ == "__main__":
    main()
