import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(); m=env.m
env._cache.clear(); env.set_clip(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\npz\LAFAN1\000065.npz')
T=env.T
def margin(t):
    env._ensure_ref(); dr=env._dref
    dr.qpos[:]=env.Q[t]; dr.qvel[:]=0; env.mj.mj_forward(m,dr)
    ys=env._sole_heights(dr); dr.qpos[1]-=float(ys.min()); env.mj.mj_forward(m,dr)
    ys=env._sole_heights(dr)
    pts=[]
    for i,g in enumerate(env._sole):
        if ys[i]<0.01:
            c=dr.geom_xpos[g]; pts.append((c[0],c[2]))
    if not pts: return -0.5
    pts=np.array(pts); com=dr.subtree_com[1]
    x0,x1=pts[:,0].min(),pts[:,0].max(); z0,z1=pts[:,1].min(),pts[:,1].max()
    dx=min(com[0]-x0,x1-com[0]); dz=min(com[2]-z0,z1-com[2])
    return float(min(dx,dz))
ms=np.array([margin(t) for t in range(0,T,5)])
print("margin (CoM to support boundary): mean %.3f min %.3f max %.3f"%(ms.mean(),ms.min(),ms.max()))
print("frac margin>0.05: %.2f ; 0..0.05: %.2f ; <0: %.2f"%((ms>0.05).mean(),((ms>=0)&(ms<=0.05)).mean(),(ms<0).mean()))
