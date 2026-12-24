import sys, json
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
SW=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stand_work_clip.npz'
qw=np.load(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\q_rest_work.npy')
def run(sigma, n_ep=20, push=0.0, prob=0.0, seed=0):
    rng=np.random.default_rng(seed)
    env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
    env._cache.clear(); env.set_clip(SW); sv=[]
    for e in range(n_ep):
        env.reset(frame=0); n=0
        for k in range(150):
            if push>0 and rng.random()<prob:
                j=rng.uniform(-1,1,2)*push
                env.d.qvel[0]+=j[0]/96.74; env.d.qvel[2]+=j[1]/96.74
            a=qw + rng.normal(0,sigma,48)
            env.step(np.clip(a,env.lo,env.hi)); n+=1
            if env.d.qpos[1]<0.6: break
        sv.append(n/30.0)
    return np.mean(sv), np.std(sv)
print("gaussian noise around q_work, NO push:")
for s in (0.0,0.002,0.005,0.01,0.02,0.03):
    m,sd=run(s); print("  sigma %.3f: surv %.2f±%.2f"%(s,m,sd), flush=True)
print("sigma .01 with pushes 6N p=.03:", run(0.01, push=6.0, prob=0.03))
