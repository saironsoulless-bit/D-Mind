import sys, json
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, torch
from track_env import RoxyTrackEnv
from eval_ramp import load_policy, eval_stand_work
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
for name,path in (('BC+DAgger',r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\bc_policy.pt'),
                  ('ppo_work@100k',r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\ppo_work_ck100k.pt'),
                  ('ppo_work@200k',r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\ppo_work_ck200k.pt')):
    p,ck=load_policy(path); st=eval_stand_work(env,p,n_ep=50)
    print("%-15s STAND_work %.2f±%.2f dev %.4f frac>=4s %.2f"%(name,st['surv_mean'],st['surv_std'],st['dev_sq'],st['frac_ge_4s']), flush=True)
# also PD baseline and qpos0 hold
SW=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stand_work_clip.npz'; qw=np.load(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\q_rest_work.npy')
env._cache.clear(); env.set_clip(SW); env.reset(frame=0); s=0
for k in range(150):
    env.step(np.clip(qw,env.lo,env.hi)); s+=1
    if env.d.qpos[1]<0.6: break
print("PD baseline ctrl=q_work: %.2f s"%(s/30.0))
