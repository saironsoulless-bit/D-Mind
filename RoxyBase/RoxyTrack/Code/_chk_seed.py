import sys, os, json
sys.path.insert(0, r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import eval_recov_baseline as E
import numpy as np, torch
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
rows=[{'clip_id':'stand_work','npz':os.path.join(E.BC,'stand_work_clip_15s.npz'),'dataset':'SOMA'}]
# check smoke under same seed as its eval (seed 0 rng state) - reproduce via seed 0
for name, path in (('smoke','recov2_smoke.pt'),('401k','recov2_run.pt'),('stage2e','ppo_vel_shape_2e_ck200k.pt')):
    pol=E.load(path); out=[]
    for ep in range(3):
        roll=E.P.ShapedRoll(env,rows,np.random.default_rng(ep)); ob=roll.reset(rows)
        n=0; recs=[]
        while True:
            with torch.no_grad(): a=pol(torch.as_tensor(ob[None],dtype=torch.float32)).numpy()[0]
            ob,rew,term,trunc,info=roll.step(np.clip(a,env.lo,env.hi)); n+=1
            if term or trunc: break
        pl=[p for p in roll.push_log if 'recovered' in p]; recs=(len(pl),sum(1 for p in pl if p['recovered']))
        out.append(round(n/30,1))
    print(name,'seed0..2 surv:',out)
