import sys, json
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, torch
from track_env import RoxyTrackEnv
from eval_ramp import load_policy
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
q_work=np.load(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\q_rest_work.npy'); hr=(env.hi-env.lo)/2.0
SW=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stand_work_clip.npz'
bc,_=load_policy(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\bc_policy.pt')
names=[j['name'] for j in env.r.joints]
env._cache.clear(); env.set_clip(SW); env.reset(frame=0)
for k in range(60):
    with torch.no_grad(): a=bc(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
    d=(a-q_work)
    if k in (0,5,10,20,30,40,50):
        top=np.argsort(-np.abs(d))[:4]
        print("k=%2d h=%.3f | mean|a-qwork| %.4f | top: %s"%(k,env.d.qpos[1],np.abs(d).mean(),[(names[i],round(float(d[i]),3)) for i in top]))
    env.step(np.clip(a,env.lo,env.hi))
    if env.d.qpos[1]<0.6: print("fell at k",k,"h",round(float(env.d.qpos[1]),3)); break
