"""Калибровка мирового CoM-терма до старта (задача 0(б)): насколько просел com-вклад на ходьбе и какой вес/масштаб вернуть."""
import sys, json, os, numpy as np, torch
sys.path.insert(0, r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from eval_ramp import load_policy
from balance_work import support_margin, MARGIN0
from _measure_world_com_walk import ref_world_margin

ROOT = r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'
BC = os.path.join(ROOT, 'Data', 'bc')
cands = json.load(open(os.path.join(BC, 'stable_candidates_v2.json'), encoding='utf-8'))['selected_clips']
IDLE_NPZ = os.path.join(ROOT, 'Data', 'dataset_v4', 'npz', 'SomaUniform', '034550.npz')
env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3

# reference world-margin distributions: 21 walking clips + idle A073
allm = []
for c in cands:
    env._cache.clear(); env.set_clip(c['npz']); T = env.T
    ms = np.array([ref_world_margin(env, t) for t in range(T)])
    allm.append(ms)
allm = np.concatenate(allm)
env._cache.clear(); env.set_clip(IDLE_NPZ); T = env.T
idle_m = np.array([ref_world_margin(env, t) for t in range(T)])
print("REF walk world-margin: n=%d mean %+.4f p10 %+.4f p50 %+.4f p90 %+.4f" % (len(allm), allm.mean(), *np.percentile(allm, [10, 50, 90])))
print("REF idle world-margin: n=%d mean %+.4f p10 %+.4f p50 %+.4f p90 %+.4f" % (len(idle_m), idle_m.mean(), *np.percentile(idle_m, [10, 50, 90])))
print("\nscale sensitivity: r_com = clip(margin/scale, 0, 1), mean over frames")
for sc in (0.0925, 0.06, 0.05, 0.04, 0.03, 0.02, 0.01):
    rw = np.clip(allm / sc, 0, 1).mean(); ri = np.clip(idle_m / sc, 0, 1).mean()
    print("  scale %.4f: ref walk r_com %.3f (x w=.10 -> %.4f/step) | idle %.3f" % (sc, rw, 0.10 * rw, ri))
# BC on walk: world r_com with scale .0925 was 0.015 (diag); old term 0.732
print("\nBC walk (diag): old r_com 0.7323 -> 0.0732/step ; world(.0925) 0.015 -> 0.0015/step ; delta -0.0717/step")
print("BC idle (diag): old 0.8287 -> 0.0829/step ; world(.0925) 0.4435 -> 0.0444/step")
print("ZERO idle: old 0.8316 ; world(.0925) 0.9434")
# total reward per step for BC walk old vs world (estimate from roll) - measured earlier in diag: not stored;
# do a quick direct measurement of total reward with old vs world on BC walk episodes.
# Choose: scale 0.05 ('5 cm') or weight compensation.
json.dump(dict(ref_walk_margin_mean=float(allm.mean()), ref_walk_p10=float(np.percentile(allm, 10)),
               ref_walk_p50=float(np.percentile(allm, 50)), ref_walk_p90=float(np.percentile(allm, 90)),
               ref_idle_margin_mean=float(idle_m.mean()),
               scales={str(sc): dict(ref_walk_r=float(np.clip(allm / sc, 0, 1).mean()), ref_idle_r=float(np.clip(idle_m / sc, 0, 1).mean()))
                       for sc in (0.0925, 0.06, 0.05, 0.04, 0.03, 0.02, 0.01)}),
          open(os.path.join(BC, 'world_com_calibration.json'), 'w'), indent=1)
