import sys, json, os, numpy as np, torch
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from eval_ramp import load_policy, eval_set, run_episode
ROOT=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'; BC=os.path.join(ROOT,'Data','bc')
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
cands=json.load(open(os.path.join(BC,'stable_candidates_v2.json'),encoding='utf-8'))['selected_clips']
def walk_cos(pol, n_ep=50, seed=11):
    rng=np.random.default_rng(seed); rcs=[]; row=[]; surv=[]
    for c in cands:
        env._cache.clear(); env.set_clip(c['npz']); T=env.T
        for e in range(n_ep):
            f0=int(rng.integers(0,max(1,T-2)))
            env.reset(frame=f0); p0=env.d.qpos[[0,2]].copy(); r0=env.Q[f0][[0,2]].copy(); n=0
            for k in range(150):
                with torch.no_grad(): a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
                env.step(np.clip(a,env.lo,env.hi)); n+=1; t=min(env.frame,T-1)
                p,qq,_,_=env.model_state(); rp,_,_,_=env.ref_state(t)
                if float(env.d.qpos[1])<0.6: break
                if float(np.linalg.norm(p-rp,axis=1).mean())>0.8: break
            pv=(env.d.qpos[[0,2]]-p0); rv=(env.Q[t][[0,2]]-r0)
            if np.linalg.norm(pv)>0.05 and np.linalg.norm(rv)>0.05: rcs.append(float(pv@rv/(np.linalg.norm(pv)*np.linalg.norm(rv)+1e-9)))
            surv.append(n/30.0)
    return float(np.mean(rcs)) if rcs else None, float(np.median(rcs)) if rcs else None, len(rcs), float(np.mean(surv))
pol,ck=load_policy(os.path.join(BC,'distill_policy.pt'))
bc,_=load_policy(os.path.join(BC,'bc_policy.pt'))
for nm,p in (('distill',pol),('BC',bc)):
    m,med,n,sv=walk_cos(p); print('%s walk cos mean %.3f median %.3f (n=%d) | mean surv %.2f s'%(nm,m,med,n,sv), flush=True)
# displacement subset stats for distill
ev=eval_set(env,pol,cands,n_ep=50)
cls=json.load(open(os.path.join(BC,'candidates_v3_classified.json'),encoding='utf-8'))
disp={c['clip_id'] for c in cls['clips'] if c['class_win']=='displacement'}
pcs=[pc for pc in ev['per_clip'] if pc['clip'] in disp]
n=sum(pc['n_ep'] for pc in pcs); ok=sum(pc['walk_ok'] for pc in pcs); gait=sum(pc.get('gait_cycle_all',0) for pc in pcs)
print('DISP n=%d clips=%d | walking %.3f | gait %.3f | surv %.2f mpjpe %.3f flight %.3f frozen %d'%(n,len(pcs),ok/n,gait/n,sum(pc['surv_mean']*pc['n_ep'] for pc in pcs)/n,sum(pc['mpjpe']*pc['n_ep'] for pc in pcs)/n,sum(pc['flight']*pc['n_ep'] for pc in pcs)/n,sum(pc['frozen'] for pc in pcs)))
json.dump(ev, open(os.path.join(BC,'distill_eval_walk.json'),'w'), indent=1)
