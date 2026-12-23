import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, csv
from track_env import RoxyTrackEnv
man=list(csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v3\dataset_manifest.csv',encoding='utf-8')))
env=RoxyTrackEnv(); m=env.m; d=env.d
sole=[i for i in range(m.ngeom) if m.geom(i).name.startswith('sole_')]
def minsole(): return min(d.geom_xpos[g][1]-(abs(d.geom_xmat[g].reshape(3,3)[1,2])*m.geom_size[g,1]+m.geom_size[g,0]) for g in sole)
found=0
for ds in ('LAFAN1','CMU_MoCap','BandaiNamco','SomaUniform','100STYLE'):
  rows=[x for x in man if x['dataset']==ds][:3]
  for row in rows:
    env.set_clip(row['npz'])
    good=[]
    for f in range(0,min(env.T,600),10):
        d.qpos[:]=env.Q[f]; env.mj.mj_forward(m,d); ms=minsole(); d.qpos[1]-=ms; env.mj.mj_forward(m,d)
        if d.ncon>=4:
            cps=np.array([d.contact[i].pos for i in range(d.ncon)])
            com=d.subtree_com[1]
            if cps[:,0].min()<=com[0]<=cps[:,0].max() and cps[:,2].min()<=com[2]<=cps[:,2].max(): good.append((f,d.ncon))
    print(ds,row['clip_id'].split('/')[-1][:28],"good frames:",good[:8],"count",len(good))
