import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(); m=env.m; d=env.d
env.set_clip("walk1_v3.npz"); env.reset(frame=325); a=env.A[325].copy()
com=d.subtree_com[1]; print("start h %.3f com %.3f %.3f ncon %d"%(d.qpos[1],com[0],com[2],d.ncon))
for k in range(60):
    env.step(a)
    if k in (0,1,2,3,5,8,12,16,20,30,45,59):
        dq=d.qpos[env.qadr]-a; j=np.argsort(-np.abs(dq))[:3]
        print("k%2d h %.3f ncon %d topdq %s com %s"%(k,d.qpos[1],d.ncon,[(env.r.joints[i]['name'],round(float(dq[i]),2)) for i in j],np.round(d.subtree_com[1][[0,2]],3)))
