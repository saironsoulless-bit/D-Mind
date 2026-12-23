import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, mujoco
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(wn=60,zeta=1.0); m=env.m; d=env.d
mujoco.mj_resetData(m,d); mujoco.mj_forward(m,d); a=np.zeros(48)
for sub in range(10):
    q=d.qpos[env.qadr]; qd=d.qvel[env.dadr]
    tau=env.kp*(a-q)-env.kd*qd
    d.ctrl[:]=np.clip(tau,-env.maxforce,env.maxforce)
    mujoco.mj_step(m,d)
    j=np.argsort(-np.abs(d.qvel[env.dadr]))[:3]
    print("sub%2d ncon %d maxqd: %s"%(sub,d.ncon,[(env.r.joints[i]['name'],round(float(d.qvel[env.dadr][i]),2)) for i in j]))
# print contact details at sub 8
print([(m.geom(c.geom1).name,m.geom(c.geom2).name,round(float(c.dist),4),np.round(c.pos,3).tolist()) for c in d.contact[:d.ncon]])
