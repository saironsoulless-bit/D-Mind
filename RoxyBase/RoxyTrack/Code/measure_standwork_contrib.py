import sys, json
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, torch
from track_env import RoxyTrackEnv
from eval_ramp import load_policy
from ppo_walk import Roll
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
SW=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stand_work_clip.npz'
W=dict(pose=0.65,anchor=0.50,contact=0.25,flight=0.20,root=0.15,vel=0.10,ee=0.15,com=0.10,cp=0.08)
class Z:
    def __call__(self,obs): return torch.zeros((1,48))
def ep(pol, n_ep=20, seed=0):
    rng=np.random.default_rng(seed); rows=[{'clip_id':'sw','npz':SW,'dataset':'SW'}]
    roll=Roll(env,rows,rng); roll.adaptive=False; roll.w=dict(W); roll.w_prog=0.30; roll.anchor_form='work'
    agg={k:0.0 for k in ('alive','prog','pose','anchor','contact','other','steps','return','surv')}
    ga={'legs':0.0,'torso':0.0,'arms':0.0}
    for e in range(n_ep):
        env._cache.clear(); env.set_clip(SW); env.reset(frame=0)
        roll.obs=env.obs(); roll.steps=0; roll.prev_a=None; roll._prev_com=env.d.subtree_com[1].copy()
        roll.ep_contrib={k:0.0 for k in ('alive','prog','pose','anchor','contact','other','steps')}
        roll._d_prev=float(np.linalg.norm(env.d.qpos[[0,2]]-env.Q[0][[0,2]]))
        g0={k:len(roll.gr_anchor[k]) for k in ga}; n=0
        for k in range(150):
            with torch.no_grad(): a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
            obs,rew,term,trunc,c,ncp,ncr=roll.step(np.clip(a,env.lo,env.hi)); n+=1
            if term or trunc: break
        ec=roll.ep_contrib
        for kk in ('alive','pose','anchor','contact','other','steps','prog'): agg[kk]+=ec[kk]/n_ep
        agg['return']+=rew/n_ep; agg['surv']+=n/30.0/n_ep
        for k in ga: ga[k]+=float(np.sum(roll.gr_anchor[k][g0[k]:]))/n_ep
    return agg,ga
print("STAND_work-режим, вклады/эпизод (5с cap), anchor work w=0.5:")
for nm,pol in (('ZERO action',Z()),('BC+DAgger',load_policy(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\bc_policy.pt')[0]),
               ('ppo_work@100k',load_policy(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\ppo_work_ck100k.pt')[0]),
               ('ppo_work@200k',load_policy(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\ppo_work_ck200k.pt')[0])):
    a,ga=ep(pol)
    print("%-14s surv %.2f steps %.0f total %.2f | alive %+.2f pose %+.2f anchor %+.2f contact %+.2f other %+.2f | anchor gr legs %+.3f torso %+.3f arms %+.3f"%(
        nm,a['surv'],a['steps'],a['return'],a['alive'],a['pose'],a['anchor'],a['contact'],a['other'],ga['legs'],ga['torso'],ga['arms']), flush=True)
