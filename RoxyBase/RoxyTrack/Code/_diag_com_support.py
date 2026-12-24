import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, torch, csv
from track_env import RoxyTrackEnv
from ppo_track2 import torso_up_y
env=RoxyTrackEnv(); m=env.m
rows=[x for x in csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\dataset_manifest.csv',encoding='utf-8')) if x['clip_id'].startswith('LAFAN1/walk1_subject1')]
env._cache.clear(); env.set_clip(rows[0]['npz']); T=env.T
# --- CoM_ref vs support (по кадрам референса)
def support_box(t):
    env._ensure_ref(); dr=env._dref
    dr.qpos[:]=env.Q[t]; dr.qvel[:]=0; env.mj.mj_forward(m,dr)
    ys=env._sole_heights(dr); dr.qpos[1]-=float(ys.min()); env.mj.mj_forward(m,dr)
    pts=[]
    for g in env._sole:
        c=dr.geom_xpos[g]; R=dr.geom_xmat[g].reshape(3,3); rad=m.geom_size[g,0]; hl=m.geom_size[g,1]
        if ys[list(env._sole).index(g)]<0.005 or True:
            pts.append((c[0],c[2]))
    pts=np.array(pts)
    grounded=[pts[i] for i,g in enumerate(env._sole) if env._sole_heights(dr)[i]<0.005]
    gnd=np.array(grounded) if grounded else pts
    com=dr.subtree_com[1]
    return com, gnd, float(gnd[:,0].min()), float(gnd[:,0].max()), float(gnd[:,1].min()), float(gnd[:,1].max())
out=[]
for t in range(0,T,10):
    com,gnd,x0,x1,z0,z1=support_box(t)
    # расстояние от CoM до ближайшей границы опоры (гориз.), отриц. = вне опоры
    dx=min(com[0]-x0, x1-com[0]); dz=min(com[2]-z0, z1-com[2])
    out.append((t,com[0],com[2],x0,x1,z0,z1,min(dx,dz),len(gnd)))
out=np.array(out)
d=out[:,7]
print("REF walk1: CoM vs support box (156 кадров):")
print("  d(CoM..граница): mean %.3f, min %.3f, max %.3f"%(d.mean(),d.min(),d.max()))
print("  кадров с CoM ВНЕ опоры (d<0): %d/%d (%.0f%%)"%((d<0).sum(),len(d),100*(d<0).mean()))
print("  число опорных капсул: mean %.1f min %d max %d"%(out[:,8].mean(),int(out[:,8].min()),int(out[:,8].max())))
# где d<0 — фазы
bad_t=out[d<0,0].astype(int)
print("  кадры вне опоры (первые 20):",bad_t[:20])
