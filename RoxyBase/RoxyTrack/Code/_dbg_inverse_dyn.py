import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, mujoco
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(wn=60,zeta=1.0); m=env.m; d=env.d
mujoco.mj_resetData(m,d); d.qpos[:]=m.qpos0; d.qvel[:]=0
mujoco.mj_forward(m,d)
d.qacc[:]=0
mujoco.mj_inverse(m,d)
tau=d.qfrc_inverse[6:]
print("required torques: min %.1f max %.1f"%(tau.min(),tau.max()))
for i in np.argsort(-np.abs(tau))[:10]:
    print("  %-16s tau %8.1f  maxforce %6.0f"%(env.r.joints[i]['name'],tau[i],env.maxforce[i]))
print("sum |tau|>maxforce:",int((np.abs(tau)>env.maxforce).sum()))
print("qfrc_constraint", np.round(d.qfrc_constraint[:6],1), "ncon",d.ncon)
