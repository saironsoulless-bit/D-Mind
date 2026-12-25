import sys, json, os, numpy as np, torch
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from eval_ramp import load_policy, eval_set, eval_stand_work
from eval_idle import IDLE_NPZ
ROOT=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'; BC=os.path.join(ROOT,'Data','bc')
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
pol,ck=load_policy(os.path.join(BC,'distill_policy.pt'))
cands=json.load(open(os.path.join(BC,'stable_candidates_v2.json'),encoding='utf-8'))['selected_clips']
# full walk
ev=eval_set(env,pol,cands,n_ep=50); s=ev['summary']
print('WALK: WALKING %.3f guard %.3f gait %.3f surv %.2f±%.2f MPJPE %.3f flight %.3f frozen %d'%(s['walking_survival'],s['walking_survival_guard'],s['gait_cycle_frac'],s['surv_mean'],s['surv_std'],s['mpjpe_mean'],s['flight_mean'],s['frozen_episodes']))
# stand
st=eval_stand_work(env,pol,n_ep=50); print('STAND_work',st)
# idle 50 ep: survival, mpjpe, cos, full clip
env._cache.clear(); env.set_clip(IDLE_NPZ); T=env.T
rng=np.random.default_rng(7)
def idle_run(f0, max_steps=900):
    env.reset(frame=f0); mp=[]; nc=[]; tl=[]; hs=[]
    pos0=env.d.qpos[[0,2]].copy()
    for k in range(max_steps):
        with torch.no_grad(): a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a,env.lo,env.hi)); t=min(env.frame,T-1)
        p,qq,tt,_=env.model_state(); rp,_,_,_=env.ref_state(t)
        mp.append(float(np.linalg.norm(p-rp,axis=1).mean())); nc.append(env.policy_ncon()); tl.append(float(tt)); hs.append(float(env.d.qpos[1]))
        if env.d.qpos[1]<0.6: break
        if env.frame>=T-1: break
    n=len(mp); dx=env.d.qpos[[0,2]]-pos0; rt=min(env.frame,T-1)
    rx=env.Q[rt][[0,2]]-env.Q[f0][[0,2]]
    cos=float((dx@rx)/(np.linalg.norm(dx)*np.linalg.norm(rx)+1e-12)) if np.linalg.norm(dx)>1e-4 and np.linalg.norm(rx)>1e-4 else None
    return dict(surv=round(n/30,2), mpjpe=round(float(np.mean(mp)),3), ncon=round(float(np.mean(nc)),2), tilt=round(float(np.mean(tl)),1), root_disp=round(float(np.linalg.norm(dx)),3), ref_disp=round(float(np.linalg.norm(rx)),3), cos=cos, h_end=round(hs[-1],3))
eps=[idle_run(int(rng.integers(0,max(1,T-2))) if e>0 else 0) for e in range(50)]
sv=np.array([x['surv'] for x in eps]); mpj=np.array([x['mpjpe'] for x in eps]); nc=np.array([x['ncon'] for x in eps]); tl=np.array([x['tilt'] for x in eps])
cos_all=[x['cos'] for x in eps if x['cos'] is not None]
ok=sum(1 for x in eps if x['surv']>=1.5 and x['mpjpe']<=0.15 and x['ncon']>=5)
print('IDLE 50: surv %.2f±%.2f mpjpe %.3f (p50 %.3f, p90 %.3f) ncon %.2f tilt %.1f | ok %.2f | cos mean %.2f (n=%d) | mean root_disp %.3f'%(
  sv.mean(),sv.std(),mpj.mean(),np.median(mpj),np.percentile(mpj,90),nc.mean(),tl.mean(),ok/50,np.mean(cos_all) if cos_all else float('nan'),len(cos_all),np.mean([x['root_disp'] for x in eps])))
print('full clip f0:', eps[0])
# target criteria
print('CRITERIA idle: MPJPE<=.05 ->',mpj.mean()<=0.05,'| cos>=.9 ->',(np.mean(cos_all) if cos_all else 0)>=0.9,'| surv>=8s ->',sv.mean()>=8)
json.dump(dict(walk=ev, stand=st, idle=dict(n_ep=50, surv_mean=float(sv.mean()), surv_std=float(sv.std()), mpjpe_mean=float(mpj.mean()), mpjpe_p50=float(np.median(mpj)), mpjpe_p90=float(np.percentile(mpj,90)), ncon_mean=float(nc.mean()), tilt_mean=float(tl.mean()), idle_track_ok=ok/50, cos_mean=float(np.mean(cos_all)) if cos_all else None, full_clip_f0=eps[0])),
          open(os.path.join(BC,'distill_eval_0step.json'),'w'), indent=1)
print('saved distill_eval_0step.json')
