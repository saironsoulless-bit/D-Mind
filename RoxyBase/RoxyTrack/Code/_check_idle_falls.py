import sys, numpy as np, torch
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from eval_ramp import load_policy
from eval_idle import IDLE_NPZ
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
pol,_=load_policy(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\distill_policy.pt')
env._cache.clear(); env.set_clip(IDLE_NPZ); T=env.T
rng=np.random.default_rng(7); falls=0; ends=0; sv=[]
for e in range(50):
    f0=0 if e==0 else int(rng.integers(0,max(1,T-2)))
    env.reset(frame=f0); n=0; fell=False
    for k in range(T-f0-1):
        with torch.no_grad(): a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a,env.lo,env.hi)); n+=1
        if float(env.d.qpos[1])<0.6: fell=True; break
    if fell: falls+=1
    else: ends+=1
    sv.append(n/30.0)
print('idle 50 random starts: fell %d, reached clip end %d | mean steps %.1f'%(falls,ends,np.mean(sv)))

