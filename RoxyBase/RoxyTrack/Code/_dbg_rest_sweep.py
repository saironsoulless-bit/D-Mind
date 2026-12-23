import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
for wn,zeta in ((60,1.0),(100,1.0),(150,1.0),(200,1.0),(150,1.5)):
    env=RoxyTrackEnv(wn=wn,zeta=zeta); m=env.m; d=env.d
    env.mj.mj_resetData(m,d); env.mj.mj_forward(m,d); a=np.zeros(48); hs=[]
    for k in range(90):
        for _ in range(8):
            q=d.qpos[env.qadr]; qd=d.qvel[env.dadr]
            tau=env.kp*(a-q)-env.kd*qd
            d.ctrl[:]=np.clip(tau,-env.maxforce,env.maxforce)
            env.mj.mj_step(m,d)
        hs.append(float(d.qpos[1]))
    print("wn=%3d z%.1f  h %.3f -> %.3f min %.3f  maxdq %.3f"%(wn,zeta,hs[0],hs[-1],min(hs),float(np.max(np.abs(d.qpos[env.qadr])))))
