import sys, json
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, torch
from track_env import RoxyTrackEnv
from eval_ramp import load_policy
from ppo_walk import Roll
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
q0=env.m.qpos0[env.qadr].copy()
STAND=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stand_clip.npz'
cands=json.load(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stable_candidates_v2.json'))['selected_clips']
bc,_=load_policy(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\bc_policy.pt')
SIG=0.35
W=dict(pose=0.65,anchor=0.02,contact=0.25,flight=0.20,root=0.15,vel=0.10,ee=0.15,com=0.10,cp=0.08)
def ep(pol, npz, seed=0, n_ep=20):
    rng=np.random.default_rng(seed); rows=[{'clip_id':'x','npz':npz,'dataset':'d'}]
    roll=Roll(env,rows,rng); roll.adaptive=False; roll.w=dict(W); roll.w_prog=0.30
    agg={k:0.0 for k in ('alive','pose','prog','anchor','contact','other','steps','return','surv','eb')}
    for e in range(n_ep):
        env._cache.clear(); env.set_clip(npz); T=env.T
        f0=0 if npz==STAND else int(rng.integers(0,max(1,T-2)))
        env.reset(frame=f0); roll.obs=env.obs(); roll.steps=0; roll.prev_a=None
        roll._prev_com=env.d.subtree_com[1].copy(); roll.ep_contrib={k:0.0 for k in ('alive','prog','pose','anchor','contact','other','steps')}
        roll._d_prev=float(np.linalg.norm(env.d.qpos[[0,2]]-env.Q[min(f0,env.T-1)][[0,2]]))
        eb=0.0; n=0
        for k in range(150):
            with torch.no_grad(): a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
            a_np=np.clip(a,env.lo,env.hi); n+=1
            eb+=float(np.mean(((env.d.qpos[env.qadr]-q0)/SIG)**2))
            obs,rew,term,trunc,c,ncp,ncr=roll.step(a_np)
            if term or trunc: break
        ec=roll.ep_contrib
        for kk in ('alive','prog','pose','anchor','contact','other','steps'): agg[kk]+=ec[kk]/n_ep
        agg['return']+=rew/n_ep; agg['surv']+=n/30.0/n_ep; agg['eb']+=eb/n_ep
    agg['eb_per_step']=agg['eb']/max(agg['steps'],1)
    return agg
a_s=ep(bc,STAND); print("BC STAND: surv %.2f total %.2f | alive %+.2f pose %+.2f prog %+.2f anchor(old) %+.2f contact %+.2f other %+.2f steps %.0f"%(
    a_s['surv'],a_s['return'],a_s['alive'],a_s['pose'],a_s['prog'],a_s['anchor'],a_s['contact'],a_s['other'],a_s['steps']))
print("   anchor(b) mean normalized sq per step %.3f -> penalty at w: %.2f (w=.5) %.1f (w=1.0); per-episode"%(
    a_s['eb_per_step'], 0.5*a_s['eb'], 1.0*a_s['eb']))
# walk: average over 5 candidate clips, 6 ep each
tot={'alive':0,'pose':0,'prog':0,'contact':0,'other':0,'steps':0,'return':0,'surv':0,'eb':0}
NN=0
for c in cands[:5]:
    a=ep(bc,c['npz'],seed=1,n_ep=6)
    for k in ('alive','pose','prog','contact','other','steps','return','surv','eb'): tot[k]+=a[k]
    tot['steps']+=0
    NN+=1
for k in tot: tot[k]/=NN
print("BC WALK (5 clips avg): surv %.2f total %.2f | alive %+.2f pose %+.2f prog %+.2f contact %+.2f other %+.2f steps %.0f"%(
    tot['surv'],tot['return'],tot['alive'],tot['pose'],tot['prog'],tot['contact'],tot['other'],tot['steps']))
print("   anchor(b) per episode: %.2f (w=.5) %.1f (w=1.0); per step %.3f"%(
    0.5*tot['eb'], tot['eb'], tot['eb']/max(tot['steps'],1)))
