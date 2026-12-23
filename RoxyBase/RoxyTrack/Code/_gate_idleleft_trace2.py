import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(); env.set_clip('_tmp_idle2.npz'); env.reset(frame=0); a=env.A[0].copy(); d=env.d; m=env.m
for k in range(90):
    env.step(a)
    if k in (30,40,50,60,70,80,89):
        print("k%2d h %.3f ncon %d maxdq %.3f com %s"%(k,d.qpos[1],d.ncon,float(np.max(np.abs(d.qpos[env.qadr]-a))),np.round(d.subtree_com[1],2)))
