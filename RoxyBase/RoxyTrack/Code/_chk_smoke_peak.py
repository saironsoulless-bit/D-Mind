import sys, os, json
sys.path.insert(0, r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import eval_recov_baseline as E
import numpy as np, torch
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
rows=[{'clip_id':'stand_work','npz':os.path.join(E.BC,'stand_work_clip_15s.npz'),'dataset':'SOMA'}]
for name, path in (('smoke','recov2_smoke.pt'),):
    pol=E.load(path)
    sv=[];rec=[];npush=[];pk=[];peaks=[]
    for ep in range(10):
        roll=E.P.ShapedRoll(env,rows,np.random.default_rng(180+ep)); ob=roll.reset(rows)
        n=0
        while True:
            with torch.no_grad(): a=pol(torch.as_tensor(ob[None],dtype=torch.float32)).numpy()[0]
            ob,rew,term,trunc,info=roll.step(np.clip(a,env.lo,env.hi)); n+=1
            if term or trunc: break
        sv.append(n/30)
        for p in roll.push_log:
            if 'recovered' in p: peaks.append((p['peak'], p['recovered'], p['amp']))
    print(name,'surv',round(float(np.mean(sv)),2),'peaks/rec:',peaks)
