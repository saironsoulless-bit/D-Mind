import sys, json
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, torch
from track_env import RoxyTrackEnv
from eval_ramp import load_policy
from ppo_walk import Roll
import reward_dm as RDM
STAND=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stand_clip.npz'
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
rows=[{'clip_id':'stand','npz':STAND,'dataset':'STAND'}]
rng=np.random.default_rng(0)
W=dict(pose=0.65,anchor=0.02,contact=0.25,flight=0.20,root=0.15,vel=0.10,ee=0.15,com=0.10,cp=0.08)
def episode_contrib(pol, n_ep=6):
    roll=Roll(env, rows, rng); roll.adaptive=False; roll.w=W; roll.w_prog=0.0
    agg={k:0.0 for k in ('alive','pose','prog','anchor','contact','other','steps','return','surv')}
    for e in range(n_ep):
        env._cache.clear(); env.set_clip(STAND); env.reset(frame=0)
        roll.obs=env.obs(); roll.steps=0; roll.prev_a=None; roll._prev_com=env.d.subtree_com[1].copy()
        roll._d_prev=0.0; roll.ep_contrib={k:0.0 for k in ('alive','prog','pose','anchor','contact','other','steps')}
        nsteps=0
        for _k in range(150):
            with torch.no_grad():
                a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
            a_np=np.clip(a,env.lo,env.hi)
            obs,rew,term,trunc,c,ncp,ncr=roll.step(a_np)
            nsteps+=1
            if term or trunc: break
        ec=roll.ep_contrib
        for kk in ('alive','prog','pose','anchor','contact','other','steps'): agg[kk]+=ec[kk]/n_ep
        agg['return']+=rew/n_ep; agg['surv']+=nsteps/30.0/n_ep
    return agg
class Z:
    def __call__(self,obs): return torch.zeros((1,48))
print("STAND clip, per episode (5 s max):")
for name,pol in (('ZERO action',Z()),('BC+DAgger',load_policy(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\bc_policy.pt')[0]),('ppo_bcwalk@200k',load_policy(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\ppo_bcwalk.pt')[0])):
    a=episode_contrib(pol)
    print("%-16s surv %.2f s | total %.2f | alive %+.2f  pose %+.2f  contact %+.2f  anchor %+.2f  other %+.2f | steps %.0f"%(
        name,a['surv'],a['return'],a['alive'],a['pose'],a['contact'],a['anchor'],a['other'],a['steps']))
print()
print("Требуемая ревизия anchor: penalty/step при w=0.02 = %.5f; чтобы вернуть STAND нужно, чтобы")
