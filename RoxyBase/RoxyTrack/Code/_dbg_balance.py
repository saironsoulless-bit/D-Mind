import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, csv
from track_env import RoxyTrackEnv
man=list(csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v3\dataset_manifest.csv',encoding='utf-8')))
env=RoxyTrackEnv(wn=60,zeta=1.0); m=env.m; d=env.d
sole=[i for i in range(m.ngeom) if m.geom(i).name.startswith('sole_')]
def minsole():
    return min(d.geom_xpos[g][1]-(abs(d.geom_xmat[g].reshape(3,3)[1,2])*m.geom_size[g,1]+m.geom_size[g,0]) for g in sole)
row=[x for x in man if x['dataset']=='BandaiNamco'][0]; env.set_clip(row['npz'])
env.reset(frame=0); a=env.A[0].copy(); env.mj.mj_forward(m,d); d.qpos[1]-=minsole(); env.mj.mj_forward(m,d)
print("after grounding: h",round(float(d.qpos[1]),3),"ncon",d.ncon)
print(" contacts:",[(m.geom(c.geom1).name,m.geom(c.geom2).name,round(float(c.dist),4)) for c in d.contact[:d.ncon]])
com=d.subtree_com[1]; print(" CoM",np.round(com,3))
pts=np.array([d.contact[i].pos for i in range(d.ncon)]); print(" contact pts x/z", np.round(pts[:,0],3), np.round(pts[:,2],3))
print(" feet sole x range:", np.round([d.geom_xpos[g][0] for g in sole],3))
for k in range(60):
    env.step(a)
    if k in (0,2,5,10,20,30,40,50,59):
        print("k%2d h %.3f ncon %d comx %.3f comz %.3f tilt? q0quat %s"%(k,d.qpos[1],d.ncon,d.subtree_com[1][0],d.subtree_com[1][2],np.round(d.qpos[3:7],2)))
