import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, mujoco
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(wn=60,zeta=1.0); m=env.m; d=env.d
mujoco.mj_resetData(m,d); mujoco.mj_forward(m,d); a=np.zeros(48)
print("qfrc_inverse[:6] at rest:",np.round(d.qfrc_inverse[:6],1) if True else '')
mujoco.mj_inverse(m,d); print("after inverse qfrc_inverse[:6]:",np.round(d.qfrc_inverse[:6],1))
for sub in range(16):
    q=d.qpos[env.qadr]; qd=d.qvel[env.dadr]
    tau=env.kp*(a-q)-env.kd*qd
    d.ctrl[:]=np.clip(tau,-env.maxforce,env.maxforce)
    mujoco.mj_step(m,d)
    print("sub%2d h %.4f ncon %d  rootv %s  max|qd| %.3f  max|tau| %.0f"%(sub,d.qpos[1],d.ncon,np.round(d.qvel[:3],2),float(np.max(np.abs(d.qvel[env.dadr]))),float(np.max(np.abs(d.ctrl)))))
