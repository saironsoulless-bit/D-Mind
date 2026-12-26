import sys, os
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
import roxy_model
from track_env import RoxyTrackEnv
QW=np.load(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\q_rest_work.npy')
for x in ('roxy_track_v3_g1gain.xml','roxy_track_v3_g1gain_sole.xml'):
    roxy_model.POS_XML=os.path.join(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code',x)
    env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
    env._cache.clear(); env.set_clip(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stand_work_clip.npz'); env.reset(frame=0)
    m=env.m; d=env.d; pts=[]
    for g in env._sole:
        c=d.geom_xpos[g]; R=d.geom_xmat[g].reshape(3,3); ax=R[:,2]*m.geom_size[g,1]
        for s in (-1,1): pts.append((c[0]+s*ax[0], c[2]+s*ax[2]))
    pts=np.array(pts)
    print(x.split('_')[-1],'sole geoms',len(env._sole),'support x[%.3f,%.3f] z[%.3f,%.3f] width %.3f length %.3f'%(pts[:,0].min(),pts[:,0].max(),pts[:,1].min(),pts[:,1].max(),pts[:,0].max()-pts[:,0].min(),pts[:,1].max()-pts[:,1].min()),'ncon',env.d.ncon, flush=True)
    n=0; hs=[]
    for k in range(150):
        env.step(np.clip(QW,env.lo,env.hi)); n+=1; hs.append(float(env.d.qpos[1]))
        if env.d.qpos[1]<0.6: break
    print('  PD-hold: surv %.2f s h_min %.3f ncon %d'%(n/30,min(hs),env.d.ncon), flush=True)
