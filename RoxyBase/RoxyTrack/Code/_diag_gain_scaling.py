import sys, json, os
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
BC=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc'
cands=json.load(open(os.path.join(BC,'stable_candidates_v2.json'),encoding='utf-8'))['selected_clips']
def run(scale):
    env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
    if scale!=1.0:
        m=env.m
        m.actuator_gainprm[:,0]*=scale
        m.actuator_biasprm[:,1]*=scale
        m.actuator_biasprm[:,2]*=scale
        m.actuator_forcerange[:,0]/=scale; m.actuator_forcerange[:,1]/=scale
    out=[]
    for ci in (0,2,4):
        c=cands[ci]; env._cache.clear(); env.set_clip(c['npz']); T=env.T; env.reset(frame=60)
        sv=0; d0=env.d.qpos[[0,2]].copy()
        for k in range(150):
            a=np.clip(env.A[min(env.frame+1,T-1)], env.lo, env.hi); env.step(a); sv+=1
            if env.d.qpos[1]<0.6: break
        out.append((sv/30, float(np.linalg.norm(env.d.qpos[[0,2]]-d0))))
    return out
for sc in (1.0, 0.5, 0.1, 0.02):
    r=run(sc); print('gain x%.2f -> surv %s'%(sc,[round(x[0],2) for x in r]), flush=True)
