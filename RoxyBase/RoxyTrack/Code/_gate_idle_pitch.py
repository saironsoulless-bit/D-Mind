import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(); m=env.m; d=env.d
env.set_clip(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v3\npz\SomaUniform\034550.npz')
idx={j['name']:i for i,j in enumerate(env.r.joints)}
base=env.A[0].copy()
for jn in ('Left_Foot_X','Right_Foot_X'):
    pass
for delta in (0,-8,-14,-20):
    a=base.copy(); a[idx['Left_Foot_X']]+=np.radians(delta); a[idx['Right_Foot_X']]+=np.radians(delta)
    a=np.clip(a,env.lo,env.hi)
    env.reset(frame=0); env.d.qpos[env.qadr]=a; env.mj.mj_forward(m,d); env.d.qpos[1]-=env._min_sole_y(); env.mj.mj_forward(m,d)
    hs=[]; md=0
    for k in range(90):
        env.step(a); hs.append(float(d.qpos[1])); md=max(md,float(np.max(np.abs(d.qpos[env.qadr]-a))))
    print("delta %+3d deg : h %.3f -> %.3f min %.3f  dth %.3f  %s"%(delta,hs[0],hs[-1],min(hs),md,"OK" if min(hs)>0.55 else "FALL"))
