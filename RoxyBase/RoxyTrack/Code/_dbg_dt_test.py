import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, mujoco
from track_env import RoxyTrackEnv
for dt in (1/240, 1/1000, 1/4000):
    env=RoxyTrackEnv(wn=60,zeta=1.0); m=env.m; d=env.d
    m.opt.timestep=dt
    mujoco.mj_resetData(m,d); mujoco.mj_forward(m,d); a=np.zeros(48)
    nsub=int(round((1/30)/dt)); hs=[]
    for k in range(30):
        for _ in range(nsub):
            q=d.qpos[env.qadr]; qd=d.qvel[env.dadr]
            tau=env.kp*(a-q)-env.kd*qd
            d.ctrl[:]=np.clip(tau,-env.maxforce,env.maxforce)
            mujoco.mj_step(m,d)
        hs.append(float(d.qpos[1]))
    print("dt=%.5f nsub=%d  h %.3f -> %.3f min %.3f maxqd %.2f"%(dt,nsub,hs[0],hs[-1],min(hs),float(np.max(np.abs(d.qvel[env.dadr])))))
