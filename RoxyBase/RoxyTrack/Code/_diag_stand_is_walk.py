import sys, json
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(); q0=env.m.qpos0[env.qadr]
# top joints deviating in stand_clip (walk1 f0) from qpos0
env._cache.clear(); env.set_clip(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stand_clip.npz')
dev=np.abs(env.Q[0][env.qadr]-q0); names=[j['name'] for j in env.r.joints]
idx=np.argsort(-dev)[:8]
print("stand_clip (==walk1 f0) vs qpos0: mean|d| %.3f | top:"%(dev.mean()), [(names[i],round(float(dev[i]),2)) for i in idx])
print("arm joints mean|d|:", round(float(np.mean([dev[i] for i,n in enumerate(names) if 'Arm' in n or 'Elbow' in n or 'Hand' in n])),3),
      "| leg joints:", round(float(np.mean([dev[i] for i,n in enumerate(names) if any(k in n for k in ('leg','Knee','Foot','Toe'))])),3))
print("stand_clip feet: L %.3f R %.3f y%.3f"%(env.Q[0][env.qadr][names.index('Left_Foot_Y')], env.Q[0][env.qadr][names.index('Right_Foot_Y')], env.Q[0][1]))
# Is qpos0 stable standing? arms in T pose -> yes per zero-action 4.97s
