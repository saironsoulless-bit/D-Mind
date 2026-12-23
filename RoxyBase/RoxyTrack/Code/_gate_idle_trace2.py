import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(); m=env.m; d=env.d
env.set_clip(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v3\npz\SomaUniform\034550.npz')
env.reset(frame=0); a=env.A[0].copy()
print("after reset ncon",d.ncon)
for i in range(d.ncon): print("  ",m.geom(d.contact[i].geom1).name,m.geom(d.contact[i].geom2).name,round(float(d.contact[i].dist),4))
print("CoM",np.round(d.subtree_com[1],3))
for k in range(40):
    env.step(a)
    if k in (0,2,5,10,20,30,39):
        print("k%2d h %.3f ncon %d com %s"%(k,d.qpos[1],d.ncon,np.round(d.subtree_com[1],3)))
