import sys, io, contextlib
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(); m=env.m
env._cache.clear(); env.set_clip(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\npz\LAFAN1\000065.npz'); env.reset(frame=0)
env.ensure_reflex(True, True)
m.actuator_gainprm[:, 0] = 0.0; m.actuator_biasprm[:, 1:3] = 0.0
ok=True
for k in range(90):
    env.step(np.zeros(48))
    if not (np.isfinite(env.d.qpos).all() and np.isfinite(env.d.qvel).all()): ok=False; break
print("finite:",ok,"h at 3s: %.3f"%env.d.qpos[1])
# also with actuators on (policy-like) — reflexes + PD
env2=RoxyTrackEnv(); env2.ensure_reflex(True, True); env2.set_clip(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\npz\LAFAN1\000065.npz'); env2.reset(frame=0)
e=[]; 
for k in range(90):
    env2.step(env2.A[min(env2.frame,env2.T-1)])
    e.append(float(np.max(np.abs(env2.d.qpos[env2.qadr]-env2.A[min(env2.frame-1,env2.T-1)]))))
print("PD=ref + reflexes: finite",bool(np.isfinite(env2.d.qpos).all()),"max tracking err %.3f"%max(e))
