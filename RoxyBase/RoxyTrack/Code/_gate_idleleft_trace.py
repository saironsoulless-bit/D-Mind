import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(); env.set_clip('_tmp_idle2.npz'); env.reset(frame=0); a=env.A[0].copy(); d=env.d; m=env.m
for k in range(30):
    env.step(a)
    if k in (0,2,5,10,20,29):
        print("k%2d h %.3f ncon %d contacts %s"%(k,d.qpos[1],d.ncon,[m.geom(d.contact[i].geom2).name.replace('sole_','') for i in range(d.ncon)]))
# top deviating joints
dq=d.qpos[env.qadr]-a; j=np.argsort(-np.abs(dq))[:5]
print("top dq:",[(env.r.joints[i]['name'],round(float(dq[i]),3)) for i in j])
