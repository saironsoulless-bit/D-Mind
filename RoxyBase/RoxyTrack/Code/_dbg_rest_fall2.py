import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(wn=60,zeta=1.0); m=env.m; d=env.d
env.mj.mj_resetData(m,d); env.mj.mj_forward(m,d)
for k in range(120):
    a=np.zeros(48)
    for _ in range(8):
        q=d.qpos[env.qadr]; qd=d.qvel[env.dadr]
        tau=env.kp*(a-q)-env.kd*qd
        d.ctrl[:]=np.clip(tau,-env.maxforce,env.maxforce)
        env.mj.mj_step(m,d)
    if k in (0,1,2,3,4,5,8,12,20,30,40,60,90,119):
        dq=d.qpos[env.qadr]; j=np.argsort(-np.abs(dq))[:4]
        print("k%3d h %.3f ncon %d topdq %s quat %s"%(k,d.qpos[1],d.ncon,[(env.r.joints[i]['name'],round(float(dq[i]),2)) for i in j], np.round(d.qpos[3:7],2)))
print("ctrl at end max",np.round(np.abs(d.ctrl).max(),1), "qvel..", np.round(d.qvel[:3],2))
