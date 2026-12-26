import sys, os
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, json, torch
import roxy_model
from track_env import RoxyTrackEnv
from eval_ramp import load_policy, eval_set, eval_stand_work
BC=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc'
cands=json.load(open(os.path.join(BC,'stable_candidates_v2.json'),encoding='utf-8'))['selected_clips']
for tag,xml in (('base g1gain',os.path.join(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code','roxy_track_v3_g1gain.xml')),('r0.045',os.path.join(BC,'_tmp_sole_r0.045.xml')),('r0.050',os.path.join(BC,'_tmp_sole_r0.050.xml'))):
    roxy_model.POS_XML=xml
    env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
    env._cache.clear(); env.set_clip(os.path.join(BC,'stand_work_clip.npz')); env.reset(frame=0)
    m=env.m; d=env.d; pts=[]
    for g in env._sole:
        c=d.geom_xpos[g]; R=d.geom_xmat[g].reshape(3,3); ax=R[:,2]*m.geom_size[g,1]; rad=m.geom_size[g,0]
        for sg in (-1,1): pts.append((c[0]+sg*ax[0], c[2]+sg*ax[2]))
    pts=np.array(pts)
    # approximate width including radius
    print('%s: width(raw) %.3f + radius -> %.3f ; length %.3f'%(tag,pts[:,0].max()-pts[:,0].min(),pts[:,0].max()-pts[:,0].min()+2*m.geom_size[env._sole[0],0],pts[:,1].max()-pts[:,1].min()), flush=True)
    pol,ck=load_policy(os.path.join(BC,'gate_policy.pt'))
    ev=eval_set(env,pol,cands,n_ep=10); st=eval_stand_work(env,pol,n_ep=10)
    s=ev['summary']
    print('   gate: WALKING %.3f surv %.2f±%.2f MPJPE %.3f flight %.3f frozen %d | STAND %.2f frac %.2f'%(s['walking_survival'],s['surv_mean'],s['surv_std'],s['mpjpe_mean'],s['flight_mean'],s['frozen_episodes'],st['surv_mean'],st['frac_ge_4s']), flush=True)
