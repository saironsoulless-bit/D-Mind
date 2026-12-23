import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, csv
from track_env import RoxyTrackEnv
man=list(csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\dataset_manifest.csv',encoding='utf-8'))) if False else None
env=RoxyTrackEnv()
tests=[('idle A073','_idle_flat.npz')]
for name,p in tests:
    env.set_clip(p); env.reset(frame=0); a=env.A[0].copy(); hs=[]; md=0
    for k in range(90):
        env.step(a); hs.append(float(env.d.qpos[1])); md=max(md,float(np.max(np.abs(env.d.qpos[env.qadr]-a))))
    print("%-12s h %.3f->%.3f min %.3f dth %.3f %s"%(name,hs[0],hs[-1],min(hs),md,"OK" if min(hs)>0.55 else "FALL"))
