import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(); m=env.m; d=env.d
sole=[i for i in range(m.ngeom) if m.geom(i).name.startswith('sole_')]
def lp():
    out=[]
    for g in sole:
        c=d.geom_xpos[g]; R=d.geom_xmat[g].reshape(3,3); r=m.geom_size[g,0]; hl=m.geom_size[g,1]
        ay=R[1,2]; p=c - R[:,2]*hl*np.sign(ay) - np.array([0,r,0]); out.append((m.geom(g).name,p[0],p[2],p[1]))
    return out
env.set_clip("walk1_v3.npz")
for f in (200,300):
    d.qpos[:]=env.Q[f]; env.mj.mj_forward(m,d); L=lp(); ms=min(x[3] for x in L); d.qpos[1]-=ms; env.mj.mj_forward(m,d); L=lp(); com=d.subtree_com[1]
    print("f",f,"com",np.round(com[[0,2]],3))
    for n,x,z,y in L: print("   %-20s x %.3f z %.3f low %.3f"%(n,x,z,y))
