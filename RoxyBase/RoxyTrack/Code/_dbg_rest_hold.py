import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(wn=60,zeta=1.0); m=env.m; d=env.d
env.mj.mj_resetData(m,d); env.mj.mj_forward(m,d)
print("rest qpos0: h",round(float(d.qpos[1]),3),"ncon",d.ncon)
hs=[]
for k in range(90):
    a=np.zeros(48)
    for _ in range(8):
        q=d.qpos[env.qadr]; qd=d.qvel[env.dadr]
        tau=env.kp*(a-q)-env.kd*qd
        d.ctrl[:]=np.clip(tau,-env.maxforce,env.maxforce)
        env.mj.mj_step(m,d)
    hs.append(float(d.qpos[1]))
print("h: start %.3f end %.3f min %.3f"%(hs[0],hs[-1],min(hs)))
print("max|dq| %.3f"%float(np.max(np.abs(d.qpos[env.qadr]))))
print("contacts",d.ncon, [(m.geom(c.geom1).name,m.geom(c.geom2).name,round(float(c.dist),4)) for c in d.contact[:3]])
