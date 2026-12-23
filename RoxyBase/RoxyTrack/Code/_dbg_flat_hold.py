import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(); m=env.m; d=env.d
sole=[i for i in range(m.ngeom) if m.geom(i).name.startswith('sole_')]
def minsole(): return min(d.geom_xpos[g][1]-(abs(d.geom_xmat[g].reshape(3,3)[1,2])*m.geom_size[g,1]+m.geom_size[g,0]) for g in sole)
env.set_clip("walk1_v3.npz")
good=[]
for f in range(0,len(env.Q),10):
    d.qpos[:]=env.Q[f]; env.mj.mj_forward(m,d); d.qpos[1]-=minsole(); env.mj.mj_forward(m,d)
    if d.ncon>=4:
        cps=np.array([d.contact[i].pos for i in range(d.ncon)]); com=d.subtree_com[1]
        inside = cps[:,0].min()<=com[0]<=cps[:,0].max() and cps[:,2].min()<=com[2]<=cps[:,2].max()
        good.append((f,d.ncon,bool(inside)))
print("frames with ncon>=4:",good[:20],"count",len(good))
if good:
    f=good[0][0]; env.reset(frame=f); a=env.A[f].copy(); env.mj.mj_forward(m,d); d.qpos[1]-=minsole(); env.mj.mj_forward(m,d)
    hs=[]
    for k in range(90):
        env.step(a); hs.append(float(d.qpos[1]))
    print("hold at f",f,": h %.3f -> %.3f min %.3f"%(hs[0],hs[-1],min(hs)))
