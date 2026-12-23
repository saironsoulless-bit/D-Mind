import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
from roxy_model import NAMES
env=RoxyTrackEnv(); m=env.m; d=env.d
# 1) static hold rest
env._cache.clear(); env.set_clip(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\npz\LAFAN1\000065.npz'); env.reset(frame=0)
d.qpos[:]=m.qpos0; d.qvel[:]=0; env.mj.mj_forward(m,d)
for k in range(90): env.step(np.zeros(48))
print("1) rest hold 3s: max|dtheta| %.4f rad, height %.3f"%(float(np.max(np.abs(d.qpos[env.qadr]-m.qpos0[env.qadr]))), d.qpos[1]))
# 2) max swing speed hip: aim at upper limit
for jn,label in (("Left_leg_Y","hip"),("Left_Knee_Y","knee"),("Left_Foot_Y","ankle")):
    idx=None
    for i,j in enumerate(env.r.joints):
        if j['name']==jn: idx=i
    if idx is None: continue
    env._cache.clear(); env.set_clip(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\npz\LAFAN1\000065.npz'); env.reset(frame=0)
    d.qpos[:]=m.qpos0; d.qvel[:]=0; env.mj.mj_forward(m,d)
    a=np.zeros(48); a[idx]=env.hi[idx] if env.hi[idx]>m.qpos0[env.qadr[idx]] else env.lo[idx]
    peak=0
    for k in range(30):
        env.step(a); peak=max(peak,abs(float(d.qvel[env.dadr[idx]])))
    print("2) %-6s peak speed %.0f deg/s (%.1f rad/s)"%(label,np.degrees(peak),peak))
# 3) jump impulse: squat then extend (both hips/knees/ankles)
env._cache.clear(); env.set_clip(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\npz\LAFAN1\000065.npz'); env.reset(frame=0)
d.qpos[:]=m.qpos0; d.qvel[:]=0; env.mj.mj_forward(m,d)
idxs=[i for i,j in enumerate(env.r.joints) if any(s in j['name'] for s in ('leg_Y','Knee_Y','Foot_Y'))]
squat=np.zeros(48); squat[idxs]=np.radians(-30)
for k in range(20): env.step(d.qpos[env.qadr]*0+env.lo*0+squat)
print("   squat height %.3f"%d.qpos[1])
ext=np.zeros(48); ext[idxs]=np.radians(10)
peakv=0
for k in range(30):
    env.step(ext); peakv=max(peakv,float(d.qvel[1]))
print("3) jump: peak vertical velocity %.2f m/s (criterion 1.5)"%peakv)
