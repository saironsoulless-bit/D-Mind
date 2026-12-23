import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(wn=150,zeta=1.0); m=env.m; d=env.d
env.mj.mj_resetData(m,d); env.mj.mj_forward(m,d); a=np.zeros(48)
print("CoM",np.round(d.subtree_com[1],3))
for k in range(90):
    for _ in range(8):
        q=d.qpos[env.qadr]; qd=d.qvel[env.dadr]
        tau=env.kp*(a-q)-env.kd*qd
        d.ctrl[:]=np.clip(tau,-env.maxforce,env.maxforce)
        env.mj.mj_step(m,d)
    if k in (0,1,2,3,5,8,12,16,20,25,30,40,60,89):
        dq=d.qpos[env.qadr]; j=np.argsort(-np.abs(dq))[:3]
        print("k%3d h %.3f ncon %d topdq %s CoM %s"%(k,d.qpos[1],d.ncon,[(env.r.joints[i]['name'],round(float(dq[i]),2)) for i in j],np.round(d.subtree_com[1],2)))
