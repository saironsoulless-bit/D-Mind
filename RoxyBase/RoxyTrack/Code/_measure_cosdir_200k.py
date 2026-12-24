import sys, json
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, torch
from track_env import RoxyTrackEnv
from eval_ramp import load_policy, run_episode
from ppo_track2 import torso_up_y
cands=json.load(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stable_candidates_v2.json'))['selected_clips']
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
p,ck=load_policy(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\ppo_walk_ck1400k.pt')
rng=np.random.default_rng(11)
allcos=[]; allprog=[]
for c in cands:
    env._cache.clear(); env.set_clip(c['npz']); T=env.T
    cs=[]; pgs=[]
    for e in range(25):
        f0=int(rng.integers(0,max(1,T-2))); env.reset(frame=f0)
        pos0=env.d.qpos[[0,2]].copy(); ref0=env.Q[f0][[0,2]].copy()
        surv=0
        for k in range(150):
            with torch.no_grad(): a=p(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
            env.step(np.clip(a,env.lo,env.hi)); surv=k+1
            if env.d.qpos[1]<0.6: break
        if surv>=45:
            pp=env.d.qpos[[0,2]]-pos0; rr=env.Q[min(f0+surv,T-1)][[0,2]]-ref0
            npn=np.linalg.norm(pp); nrp=np.linalg.norm(rr)
            cs.append(float(pp@rr/(npn*nrp+1e-9)) if npn>1e-3 and nrp>1e-3 else 0.0)
            pgs.append(float(npn/(nrp+1e-9)))
    if cs: allcos+=cs; allprog+=pgs
print("200k (ck1400k): эпизодов со surv>=1.5с: %d; mean cos_dir %.2f, median %.2f; mean root_progress %.2f"%(
    len(allcos), np.mean(allcos) if allcos else -1, np.median(allcos) if allcos else -1, np.mean(allprog) if allprog else -1))
print("  frac cos>0.5: %.2f ; frac prog>=0.5: %.2f"%(
    np.mean(np.array(allcos)>0.5) if allcos else -1, np.mean(np.array(allprog)>=0.5) if allprog else -1))
