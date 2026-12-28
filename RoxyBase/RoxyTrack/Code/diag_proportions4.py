import sys, os, json
sys.path.insert(0, r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import roxy_model
roxy_model.POS_XML=os.path.join(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code','roxy_track_v3_g1gain_sole.xml')
import numpy as np, mujoco
from track_env import RoxyTrackEnv
BC=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc'
env=RoxyTrackEnv(); env.ensure_reflex(True,True)
env._cache.clear(); env.set_clip(os.path.join(BC,'stand_work_clip_15s.npz')); env.reset(frame=0)
m=env.m; d=env.d; mujoco.mj_forward(m,d)
zs=[];ys=[]
for i in env._sole:
    R=d.geom_xmat[i].reshape(3,3); c=d.geom_xpos[i]; hl=m.geom_size[i][1]; rad=m.geom_size[i][0]
    for s in (-1,1):
        p=c+R[:,2]*hl*s; zs.append(p[2]); ys.append(p[1])
    zs += [c[2]-rad, c[2]+rad]; ys += [c[1]-rad, c[1]+rad]
print('foot z extent (cap endpoints +-rad): %.3f'%(max(zs)-min(zs)))
print('foot y extent: %.3f'%(max(ys)-min(ys)))
res=json.load(open(os.path.join(BC,'diag_proportions.json')))
res['foot_len_m']=round(float(max(zs)-min(zs)),3); res['foot_width_m']=round(float(max(ys)-min(ys)),3)
res['height_est_m']=1.577
res['com_over_height']=round(res['com_y']/1.577,3)
json.dump(res, open(os.path.join(BC,'diag_proportions.json'),'w'), indent=1)
print('com_y',res['com_y'],'com/height',res['com_over_height'],'foot_len',res['foot_len_m'])
