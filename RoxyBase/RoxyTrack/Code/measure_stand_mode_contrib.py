import sys, json
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, torch
from track_env import RoxyTrackEnv
from eval_ramp import load_policy
from ppo_walk import Roll
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
STAND=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stand_clip.npz'
rows=[{'clip_id':'stand','npz':STAND,'dataset':'STAND'}]
W=dict(pose=0.65,anchor=0.70,contact=0.25,flight=0.20,root=0.15,vel=0.10,ee=0.15,com=0.10,cp=0.08)
class Z:
    def __call__(self,obs): return torch.zeros((1,48))
def ep(pol, npz, n_ep=10, seed=0):
    rng=np.random.default_rng(seed)
    roll=Roll(env,rows if npz==STAND else [{'clip_id':'x','npz':npz,'dataset':'d'}],rng)
    roll.adaptive=False; roll.w=dict(W); roll.w_prog=0.30; roll.anchor_form='rest'
    agg={k:0.0 for k in ('alive','prog','pose','anchor','contact','other','steps','return','surv')}
    for e in range(n_ep):
        env._cache.clear(); env.set_clip(npz); T=env.T
        env.reset(frame=0 if npz==STAND else int(rng.integers(0,max(1,T-2))))
        roll.obs=env.obs(); roll.steps=0; roll.prev_a=None; roll._prev_com=env.d.subtree_com[1].copy()
        roll.ep_contrib={k:0.0 for k in ('alive','prog','pose','anchor','contact','other','steps')}
        roll._d_prev=float(np.linalg.norm(env.d.qpos[[0,2]]-env.Q[min(env.frame,env.T-1)][[0,2]]))
        n=0
        for k in range(150):
            with torch.no_grad(): a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
            obs,rew,term,trunc,c,ncp,ncr=roll.step(np.clip(a,env.lo,env.hi)); n+=1
            if term or trunc: break
        ec=roll.ep_contrib
        for kk in ('alive','prog','pose','anchor','contact','other','steps'): agg[kk]+=ec[kk]/n_ep
        agg['return']+=rew/n_ep; agg['surv']+=n/30.0/n_ep
    return agg
print("STAND-режим, per episode (5с cap), anchor rest w=0.70:")
for name,pol in (('ZERO action',Z()),
                 ('BC+DAgger',load_policy(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\bc_policy.pt')[0]),
                 ('ppo_arep@200k',load_policy(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\ppo_arep_ck200k.pt')[0])):
    a=ep(pol,STAND)
    print("%-15s surv %.2f steps %.0f total %.2f | alive %+.2f pose %+.2f anchor %+.2f contact %+.2f other %+.2f"%(
        name,a['surv'],a['steps'],a['return'],a['alive'],a['pose'],a['anchor'],a['contact'],a['other']), flush=True)
