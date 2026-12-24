import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, csv, torch
from track_env import RoxyTrackEnv
from ppo_track2 import torso_up_y
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
rows=[x for x in csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\dataset_manifest.csv',encoding='utf-8')) if x['clip_id'].startswith('LAFAN1/walk1_subject1')]
npz=rows[0]['npz']; env._cache.clear(); env.set_clip(npz); T=env.T
rng=np.random.default_rng(11); sv=[]
for e in range(50):
    env.reset(frame=int(rng.integers(0,max(1,T-2))))
    for k in range(150):
        env.step(env.A[min(env.frame,env.T-1)])
        if env.d.qpos[1]<0.6: break
    sv.append(k/30.0)
sv=np.array(sv)
print("PD=ref walk1 (50 эп., 5 с лимит): mean %.2f ± %.2f, median %.2f, p10 %.2f, p90 %.2f, max %.2f"%(
    sv.mean(),sv.std(),np.median(sv),np.percentile(sv,10),np.percentile(sv,90),sv.max()))
print("  >=1.5с: %d/50; >=4с: %d/50"%( (sv>=1.5).sum(),(sv>=4).sum()))
