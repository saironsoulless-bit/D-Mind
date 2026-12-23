import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, csv
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(); m=env.m; d=env.d
sole=[i for i in range(m.ngeom) if m.geom(i).name.startswith('sole_')]
print("sole geoms",[m.geom(i).name for i in sole])
def minsole():
    ys=[]
    for g in sole:
        c=d.geom_xpos[g]; R=d.geom_xmat[g].reshape(3,3); r=m.geom_size[g,0]; hl=m.geom_size[g,1]
        # capsule axis = local z
        ys.append(c[1]-(abs(R[1,2])*hl+r))
    return min(ys)
man=list(csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v3\dataset_manifest.csv',encoding='utf-8')))
for ds in ('LAFAN1','CMU_MoCap','BandaiNamco','SomaUniform','100STYLE'):
    row=[x for x in man if x['dataset']==ds][0]; env.set_clip(row['npz'])
    vals=[]
    for f in range(0,min(env.T,300),20):
        d.qpos[:]=env.Q[f]; env.mj.mj_forward(m,d); vals.append(minsole())
    print("%-12s minsole y over frames: min %.3f max %.3f mean %.3f"%(ds,min(vals),max(vals),np.mean(vals)))
