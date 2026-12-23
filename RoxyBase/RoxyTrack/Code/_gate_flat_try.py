import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(); m=env.m; d=env.d
sole=env._sole
env.set_clip("walk1_v3.npz")
def lows():
    return np.array([d.geom_xpos[g][1]-(abs(d.geom_xmat[g].reshape(3,3)[1,2])*m.geom_size[g,1]+m.geom_size[g,0]) for g in sole])
best=[]
for f in range(0,len(env.Q),5):
    d.qpos[:]=env.Q[f]; env.mj.mj_forward(m,d); l=lows(); d.qpos[1]-=l.min(); env.mj.mj_forward(m,d); l=lows()
    n=np.sum(l<0.004)
    best.append((int(n),f,round(float(l.min()),3)))
best.sort(reverse=True); print("top frames by #capsules within 4mm:",best[:10])
# try hold on frame with max
for n,f,_ in best[:3]:
    env.reset(frame=f); a=env.A[f].copy(); hs=[]; md=0
    for k in range(90):
        env.step(a); hs.append(float(d.qpos[1])); md=max(md,float(np.max(np.abs(d.qpos[env.qadr]-a))))
    print("frame %d (n=%d): h %.3f -> %.3f min %.3f maxdth %.3f %s"%(f,n,hs[0],hs[-1],min(hs),md,"OK" if min(hs)>0.5 else "FALL"))
