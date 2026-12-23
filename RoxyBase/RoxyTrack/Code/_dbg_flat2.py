import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(); m=env.m; d=env.d
sole=[i for i in range(m.ngeom) if m.geom(i).name.startswith('sole_')]
def minsole(): return min(d.geom_xpos[g][1]-(abs(d.geom_xmat[g].reshape(3,3)[1,2])*m.geom_size[g,1]+m.geom_size[g,0]) for g in sole)
env.set_clip("walk1_v3.npz")
rows=[]
for f in range(0,len(env.Q),10):
    d.qpos[:]=env.Q[f]; env.mj.mj_forward(m,d); ms=minsole(); d.qpos[1]-=ms; env.mj.mj_forward(m,d)
    ys=[]
    for side in ('Left','Right'):
        gs=[g for g in sole if (('Left' in m.geom(g).name)==(side=='Left'))]
        ys.append(min(d.geom_xpos[g][1]-(abs(d.geom_xmat[g].reshape(3,3)[1,2])*m.geom_size[g,1]+m.geom_size[g,0]) for g in gs))
    rows.append((f,d.ncon,round(ys[0],3),round(ys[1],3)))
print([r for r in rows if r[1]>=2][:20])
print("max ncon",max(r[1] for r in rows))
