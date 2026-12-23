import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, csv
from track_env import RoxyTrackEnv
man=list(csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v3\dataset_manifest.csv',encoding='utf-8')))
row=[m for m in man if m['dataset']=='LAFAN1'][0]
for wn,zeta in ((30,1.0),(45,1.0),(60,1.0),(60,1.5),(80,1.5)):
    env=RoxyTrackEnv(wn=wn,zeta=zeta)
    env.set_clip(row['npz']); env.reset(frame=0)
    a=env.A[0].copy()
    hs=[]
    for k in range(90):
        env.step(a); hs.append(float(env.d.qpos[1]))
    dth=float(np.max(np.abs(env.d.qpos[env.qadr]-a)))
    print("wn=%2d zeta=%.1f  h0 %.3f -> end %.3f min %.3f  maxdtheta %.3f"%(wn,zeta,hs[0],hs[-1],min(hs),dth))
