import sys, subprocess
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, csv
from track_env import RoxyTrackEnv
from roxy_model import NAMES as RN
warn_count=[0]
man=[r for r in csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\dataset_manifest.csv',encoding='utf-8')) if r['dataset']!='100STYLE']
picks=[r for r in man if r['split']=='val'][:10]
env=RoxyTrackEnv()
# monkeypatch to count warnings
import mujoco
for mode in ('ref','zero'):
    bad=0
    for r in picks:
        env._cache.clear(); env.set_clip(r['npz']); env.reset(frame=0)
        for k in range(90):
            t=min(env.frame,env.T-1); env.step(env.A[t] if mode=='ref' else np.zeros(48))
        if not (np.isfinite(env.d.qpos).all() and np.isfinite(env.d.qvel).all()): bad+=1
    print(mode,"bad",bad,"/10")
# PD=ref walk1 survival
env._cache.clear(); env.set_clip(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\npz\LAFAN1\000065.npz'); env.reset(frame=0)
s=0
for k in range(150):
    t=min(env.frame,env.T-1); env.step(env.A[t])
    mp=float(np.linalg.norm(env.d.xpos[[env.m.body(n.replace(' ','_')).id for n in RN]]-env.ref_state(t)[0],axis=1).mean())
    if mp>0.5 or env.d.qpos[1]<0.6: break
    s+=1
print("PD=ref walk1 survival %.2f s (terminated: mpjpe>0.5 or h<0.6)"%(s/30))

