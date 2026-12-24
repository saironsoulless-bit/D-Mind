import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, csv
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(); m=env.m
man=list(csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\dataset_manifest.csv',encoding='utf-8')))
row=[r for r in man if r['clip_id'].startswith('LAFAN1/walk1_subject1')][0]
env._cache.clear(); env.set_clip(row['npz']); T=env.T
ns=np.array([env.ref_ncon(t) for t in range(0,T,3)])
print("REF walk1 flight pct (ncon_ref==0): %.2f pct  (ncon mean %.2f, min %d)"%(100*(ns==0).mean(),ns.mean(),ns.min()))
# сколько подряд нулевых кадров макс
run=0;mx=0
for v in ns:
    run = run+1 if v==0 else 0; mx=max(mx,run)
print("  max consecutive zero-contact (3-frame stride):",mx)
