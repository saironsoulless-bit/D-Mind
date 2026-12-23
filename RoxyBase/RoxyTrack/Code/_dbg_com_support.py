import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, csv
from track_env import RoxyTrackEnv
man=list(csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v3\dataset_manifest.csv',encoding='utf-8')))
env=RoxyTrackEnv(); m=env.m; d=env.d
sole=[i for i in range(m.ngeom) if m.geom(i).name.startswith('sole_')]
def minsole(): return min(d.geom_xpos[g][1]-(abs(d.geom_xmat[g].reshape(3,3)[1,2])*m.geom_size[g,1]+m.geom_size[g,0]) for g in sole)
for ds in ('LAFAN1','CMU_MoCap','BandaiNamco','SomaUniform','100STYLE'):
    row=[x for x in man if x['dataset']==ds][0]; env.set_clip(row['npz'])
    for f in (0, env.T//2):
        env.reset(frame=f); env.mj.mj_forward(m,d); d.qpos[1]-=minsole(); env.mj.mj_forward(m,d)
        com=d.subtree_com[1]
        # support: contact points
        cps=np.array([d.contact[i].pos for i in range(d.ncon)]) if d.ncon else np.zeros((0,3))
        xs=cps[:,0] if len(cps) else [0]; zs=cps[:,2] if len(cps) else [0]
        print("%-11s f%5d ncon %2d  CoM (%.3f, %.3f)  support x[%.3f..%.3f] z[%.3f..%.3f]"%(ds,f,d.ncon,com[0],com[2],min(xs),max(xs),min(zs),max(zs)))
