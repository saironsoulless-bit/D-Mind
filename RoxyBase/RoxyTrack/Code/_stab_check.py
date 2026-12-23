import sys, io, contextlib; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, csv, mujoco
from track_env import RoxyTrackEnv
man=[r for r in csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\dataset_manifest.csv',encoding='utf-8')) if r['dataset']!='100STYLE']
picks=[r for r in man if r['split']=='val'][:10]
env=RoxyTrackEnv()
def run(mode, npz, seconds=3.0):
    env._cache.clear(); env.set_clip(npz); env.reset(frame=0)
    n=int(seconds*30)
    for k in range(n):
        t=min(env.frame,env.T-1)
        a = env.A[t] if mode=='ref' else np.zeros(48)
        env.step(a)
    return np.isfinite(env.d.qpos).all() and np.isfinite(env.d.qvel).all()
warn=[]
for mode in ('ref','zero'):
    bad=0
    for r in picks:
        try:
            if not run(mode, r['npz']): bad+=1
        except Exception as e: bad+=1
    print("%-5s: bad %d / %d"%(mode,bad,len(picks)))
