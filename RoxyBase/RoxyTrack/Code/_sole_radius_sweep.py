import sys, os, re
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
import roxy_model
from track_env import RoxyTrackEnv
BC=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc'; QW=np.load(os.path.join(BC,'q_rest_work.npy'))
src=open(os.path.join(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code','roxy_track_v3_g1gain.xml'),encoding='utf-8').read()
pat=re.compile(r'(<geom name="sole_[A-Za-z0-9_]+" type="capsule" fromto="[^"]+" size=")(0\.03000)(")')
for r_new in (0.040,0.045,0.050,0.060):
    s2=pat.sub(lambda m: m.group(1)+('%.5f'%r_new)+m.group(3), src)
    out=os.path.join(BC,'_tmp_sole_r%.3f.xml'%r_new); open(out,'w',encoding='utf-8').write(s2)
    roxy_model.POS_XML=out
    env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
    env._cache.clear(); env.set_clip(os.path.join(BC,'stand_work_clip.npz')); env.reset(frame=0)
    m=env.m; d=env.d; pts=[]
    for g in env._sole:
        c=d.geom_xpos[g]; R=d.geom_xmat[g].reshape(3,3); ax=R[:,2]*m.geom_size[g,1]
        for sg in (-1,1): pts.append((c[0]+sg*ax[0]+ (0), c[2]+sg*ax[2]))
    pts=np.array(pts)
    n=0; hs=[]
    for k in range(150):
        env.step(np.clip(QW,env.lo,env.hi)); n+=1; hs.append(float(env.d.qpos[1]))
        if env.d.qpos[1]<0.6: break
    print('radius %.3f: width %.3f length %.3f | PD-hold %.2f s h_min %.3f ncon %d'%(r_new,pts[:,0].max()-pts[:,0].min(),pts[:,1].max()-pts[:,1].min(),n/30,min(hs),env.d.ncon), flush=True)
