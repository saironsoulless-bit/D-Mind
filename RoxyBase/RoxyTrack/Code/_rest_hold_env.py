import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(); m=env.m; d=env.d
env.set_clip(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v3\npz\SomaUniform\034550.npz')
env.reset(frame=0)
print("reset ok; grounded h=%.3f ncon=%d"%(d.qpos[1],d.ncon))
# rest-hold: set qpos to qpos0, ctrl=0
d.qpos[:]=m.qpos0; d.qvel[:]=0; env.mj.mj_forward(m,d)
a=np.zeros(48); hs=[]
for k in range(90):
    env.step(a); hs.append(float(d.qpos[1]))
print("rest hold: h %.3f -> %.3f min %.3f  maxdq %.3f"%(hs[0],hs[-1],min(hs),float(np.max(np.abs(d.qpos[env.qadr])))))
