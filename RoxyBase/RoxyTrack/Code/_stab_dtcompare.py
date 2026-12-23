import sys, io, contextlib, warnings
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, csv, mujoco
from track_env import RoxyTrackEnv
man=[r for r in csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\dataset_manifest.csv',encoding='utf-8')) if r['dataset']!='100STYLE']
picks=[r for r in man if r['split']=='val'][:10]
env=RoxyTrackEnv()
for nsub in (8,16):
    env.n_substeps=nsub; env.dt=env.dt_ctrl/nsub; env.m.opt.timestep=env.dt
    bad=0
    for r in picks:
        env._cache.clear(); env.set_clip(r['npz']); env.reset(frame=0)
        for k in range(60):
            env.step(env.A[min(env.frame,env.T-1)])
        if not (np.isfinite(env.d.qpos).all() and np.isfinite(env.d.qvel).all()): bad+=1
    print("dt=%.5f (substeps %d): bad %d/10"%(env.dt,nsub,bad))
