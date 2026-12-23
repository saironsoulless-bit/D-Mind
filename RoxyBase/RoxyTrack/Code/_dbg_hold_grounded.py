import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, csv
from track_env import RoxyTrackEnv
man=list(csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v3\dataset_manifest.csv',encoding='utf-8')))
env=RoxyTrackEnv(wn=60,zeta=1.0); m=env.m; d=env.d
sole=[i for i in range(m.ngeom) if m.geom(i).name.startswith('sole_')]
def minsole():
    ys=[]
    for g in sole:
        c=d.geom_xpos[g]; R=d.geom_xmat[g].reshape(3,3); ys.append(c[1]-(abs(R[1,2])*m.geom_size[g,1]+m.geom_size[g,0]))
    return min(ys)
for ds in ('LAFAN1','CMU_MoCap','BandaiNamco','SomaUniform','100STYLE'):
    row=[x for x in man if x['dataset']==ds][0]; env.set_clip(row['npz'])
    for f in (0, env.T//2):
        env.reset(frame=f); a=env.A[f].copy()
        env.mj.mj_forward(m,d); ms=minsole()
        env.d.qpos[1]-=ms; env.mj.mj_forward(m,d)
        hs=[]
        for k in range(90):
            env.step(a); hs.append(float(env.d.qpos[1]))
        print("%-11s f%5d  shift %.3f -> h %.3f -> %.3f (min %.3f) dth %.3f"%(ds,f,ms,hs[0],hs[-1],min(hs),float(np.max(np.abs(env.d.qpos[env.qadr]-a)))))
