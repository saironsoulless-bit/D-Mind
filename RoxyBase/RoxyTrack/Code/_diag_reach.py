import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, csv
from track_env import RoxyTrackEnv
env=RoxyTrackEnv()
V4=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4'
rows=[r for r in csv.DictReader(open(V4+r'\dataset_manifest.csv',encoding='utf-8')) if r['dataset']!='100STYLE']
rng=np.random.default_rng(0)
picks=[rows[i] for i in rng.choice(len(rows), size=8, replace=False)]
print("=== 1. REACHABILITY: action=A_ref, PD ===")
for r in picks:
    env._cache.clear(); env.set_clip(r['npz']); env.reset(frame=0)
    a=env.A[0].copy()
    errs=[]
    for k in range(30):
        env.step(a)
        errs.append(float(np.max(np.abs(env.d.qpos[env.qadr]-a))))
    print("  %-28s err after 1 step %.4f, after 30 steps %.4f rad"%(r['clip_id'].split('/')[-2][:28], errs[0], errs[-1]))
