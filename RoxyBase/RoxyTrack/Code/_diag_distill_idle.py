import sys, json, os, numpy as np, torch
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from eval_ramp import load_policy
from eval_idle import IDLE_NPZ
ROOT=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'; BC=os.path.join(ROOT,'Data','bc')
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
pol,_=load_policy(os.path.join(BC,'distill_policy.pt'))
env._cache.clear(); env.set_clip(IDLE_NPZ); T=env.T
print('T',T)
def run(f0):
    env.reset(frame=f0); mp=[]; nc=[]; hs=[]
    for k in range(T-f0-1):
        with torch.no_grad(): a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a,env.lo,env.hi)); t=min(env.frame,T-1)
        p,qq,_,_=env.model_state(); rp,_,_,_=env.ref_state(t)
        mp.append(float(np.linalg.norm(p-rp,axis=1).mean())); nc.append(env.policy_ncon()); hs.append(float(env.d.qpos[1]))
        if env.d.qpos[1]<0.6: break
    return len(mp), float(np.mean(mp)), float(np.mean(nc)), hs[-1]
for f0 in range(0,T-1,30):
    n,mp,nc,h=run(f0); print('f0 %3d: steps %3d (%.2fs) mpjpe %.3f ncon %.2f h_end %.2f'%(f0,n,n/30,mp,nc,h))
