import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(); m=env.m; d=env.d
env.set_clip("walk1_v3.npz"); env.reset(frame=325); a=env.A[325].copy()
for k in range(30):
    env.step(a)
    if k in (0,3,6,10,20):
        cs=[(m.geom(d.contact[i].geom1).name+'|'+m.geom(d.contact[i].geom2).name, round(float(d.contact[i].dist),4), round(float(d.contact[i].pos[2]),3)) for i in range(d.ncon)]
        print("k%2d ncon %d comz %.3f %s"%(k,d.ncon,d.subtree_com[1][2],cs))
