import sys, json, os, numpy as np, torch
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from eval_ramp import load_policy, eval_set, eval_stand_work
import eval_idle as EID
ROOT=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'; BC=os.path.join(ROOT,'Data','bc')
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
pol,ck=load_policy(os.path.join(BC,'gate_policy.pt'))
cands=json.load(open(os.path.join(BC,'stable_candidates_v2.json'),encoding='utf-8'))['selected_clips']
idle=EID.eval_idle(env,pol,n_ep=50); evw=eval_set(env,pol,cands,n_ep=50); s=evw['summary']; st=eval_stand_work(env,pol,n_ep=50)
print('GATE_POLICY (learned): IDLE surv %.2f±%.2f mpjpe %.3f p50 %.3f ncon %.2f ok %.2f tilt %.1f | WALKING %.3f guard %.3f gait %.3f surv %.2f±%.2f MPJPE %.3f flight %.3f frozen %d | STAND %.2f frac %.2f'%(
  idle['surv_mean'],idle['surv_std'],idle['mpjpe_mean'],idle['mpjpe_p50'],idle['ncon_mean'],idle['idle_track_ok'],idle['full_clip_from_f0']['tilt_mean'],
  s['walking_survival'],s['walking_survival_guard'],s['gait_cycle_frac'],s['surv_mean'],s['surv_std'],s['mpjpe_mean'],s['flight_mean'],s['frozen_episodes'],st['surv_mean'],st['frac_ge_4s']), flush=True)
print('idle full f0:', idle['full_clip_from_f0'])
cls=json.load(open(os.path.join(BC,'candidates_v3_classified.json'),encoding='utf-8'))
disp={c['clip_id'] for c in cls['clips'] if c['class_win']=='displacement'}
pcs=[pc for pc in evw['per_clip'] if pc['clip'] in disp]; n=sum(pc['n_ep'] for pc in pcs); ok=sum(pc['walk_ok'] for pc in pcs); gait=sum(pc.get('gait_cycle_all',0) for pc in pcs)
print('DISP n=%d walking %.3f gait %.3f surv %.2f mpjpe %.3f flight %.3f frozen %d'%(n,ok/n,gait/n,sum(pc['surv_mean']*pc['n_ep'] for pc in pcs)/n,sum(pc['mpjpe']*pc['n_ep'] for pc in pcs)/n,sum(pc['flight']*pc['n_ep'] for pc in pcs)/n,sum(pc['frozen'] for pc in pcs)))
json.dump(dict(idle={k:v for k,v in idle.items() if k!='per_ep'},walk=evw,stand=st,note='gate_policy.pt: supervised distill on gate rollouts (smooth .40), init distill, 200k'),open(os.path.join(BC,'gate_policy_eval.json'),'w'),indent=1)
# cos
rng=np.random.default_rng(11); rcs=[]
for c in cands:
    env._cache.clear(); env.set_clip(c['npz']); T=env.T
    for e in range(50):
        f0=int(rng.integers(0,max(1,T-2))); env.reset(frame=f0); p0=env.d.qpos[[0,2]].copy(); r0=env.Q[f0][[0,2]].copy()
        for k in range(150):
            with torch.no_grad(): a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
            env.step(np.clip(a,env.lo,env.hi)); n2=k+1; t=min(env.frame,T-1)
            if float(env.d.qpos[1])<0.6: break
        pv=env.d.qpos[[0,2]]-p0; rv=env.Q[t][[0,2]]-r0
        if np.linalg.norm(pv)>0.05 and np.linalg.norm(rv)>0.05: rcs.append(float(pv@rv/(np.linalg.norm(pv)*np.linalg.norm(rv)+1e-9)))
print('cos mean %.3f median %.3f n=%d'%(np.mean(rcs),np.median(rcs),len(rcs)))
