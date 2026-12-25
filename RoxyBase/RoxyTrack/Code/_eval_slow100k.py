import sys, json, os, numpy as np, torch
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from eval_ramp import load_policy, eval_set, eval_stand_work
ROOT=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'; BC=os.path.join(ROOT,'Data','bc')
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
cands=json.load(open(os.path.join(BC,'stable_candidates_v2.json'),encoding='utf-8'))['selected_clips']
pol,ck=load_policy(os.path.join(BC,'ppo_lat_slow_ck100k.pt'))
ev=eval_set(env,pol,cands,n_ep=50); s=ev['summary']; st=eval_stand_work(env,pol,n_ep=50)
print('slow_ck100k step',ck.get('global_step'),'| WALKING %.3f guard %.3f gait %.3f surv %.2f±%.2f MPJPE %.3f flight %.3f frozen %d | lat_frac_pos %s lat_margin_mean %s | STAND %.2f frac %.2f'%(
  s['walking_survival'],s['walking_survival_guard'],s['gait_cycle_frac'],s['surv_mean'],s['surv_std'],s['mpjpe_mean'],s['flight_mean'],s['frozen_episodes'],s.get('lat_frac_pos_mean'),s.get('lat_margin_mean'),st['surv_mean'],st['frac_ge_4s']), flush=True)
# cos
rng=np.random.default_rng(11); rcs=[]
for c in cands:
    env._cache.clear(); env.set_clip(c['npz']); T=env.T
    for e in range(50):
        f0=int(rng.integers(0,max(1,T-2))); env.reset(frame=f0); p0=env.d.qpos[[0,2]].copy(); r0=env.Q[f0][[0,2]].copy()
        for k in range(150):
            with torch.no_grad(): a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
            env.step(np.clip(a,env.lo,env.hi)); t=min(env.frame,T-1)
            if float(env.d.qpos[1])<0.6: break
        pv=env.d.qpos[[0,2]]-p0; rv=env.Q[t][[0,2]]-r0
        if np.linalg.norm(pv)>0.05 and np.linalg.norm(rv)>0.05: rcs.append(float(pv@rv/(np.linalg.norm(pv)*np.linalg.norm(rv)+1e-9)))
print('cos mean %.3f median %.3f n=%d'%(np.mean(rcs),np.median(rcs),len(rcs)))
json.dump(dict(walk=ev,stand=st,cos_mean=float(np.mean(rcs)),cos_median=float(np.median(rcs))),open(os.path.join(BC,'ppo_lat_slow_ck100k_eval.json'),'w'),indent=1)
