import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, csv
from track_env import RoxyTrackEnv
man=list(csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v3\dataset_manifest.csv',encoding='utf-8')))
env=RoxyTrackEnv(wn=60,zeta=1.0)
picks=[('LAFAN1',0),('LAFAN1',5),('CMU_MoCap',0),('CMU_MoCap',10),('BandaiNamco',0),('BandaiNamco',3),('SomaUniform',0),('100STYLE',0),('100STYLE',10)]
for ds,idx in picks:
    rows=[m for m in man if m['dataset']==ds]
    row=rows[idx]; env.set_clip(row['npz'])
    T=env.T
    for f in (0, T//4, T//2):
        env.reset(frame=f); a=env.A[f].copy(); hs=[]
        for k in range(90):
            env.step(a); hs.append(float(env.d.qpos[1]))
        dth=float(np.max(np.abs(env.d.qpos[env.qadr]-a)))
        print("%-11s %s f%5d/%d  h %.3f->%.3f (min %.3f)  dth %.3f"%(ds,row['clip_id'].split('/')[-1][:24],f,T,hs[0],hs[-1],min(hs),dth))
