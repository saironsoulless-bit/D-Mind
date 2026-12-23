import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(); m=env.m; d=env.d
sole=[i for i in range(m.ngeom) if m.geom(i).name.startswith('sole_')]
def minsole(): return min(d.geom_xpos[g][1]-(abs(d.geom_xmat[g].reshape(3,3)[1,2])*m.geom_size[g,1]+m.geom_size[g,0]) for g in sole)
env.set_clip("walk1_v3.npz")
for f in (0,100,200,300,400,500,600,700):
    d.qpos[:]=env.Q[f]; env.mj.mj_forward(m,d); ms=minsole(); d.qpos[1]-=ms; env.mj.mj_forward(m,d)
    # per foot lowest and orientation
    ys=[]
    for side in ('Left','Right'):
        gs=[g for g in sole if ('Left' in m.geom(g).name)==(side=='Left')]
        ys.append(min(d.geom_xpos[g][1]-(abs(d.geom_xmat[g].reshape(3,3)[1,2])*m.geom_size[g,1]+m.geom_size[g,0]) for g in gs))
    print("f%4d ncon %d  shift %.3f  leftlow %.3f rightlow %.3f"%(f,d.ncon,ms,ys[0],ys[1]))
