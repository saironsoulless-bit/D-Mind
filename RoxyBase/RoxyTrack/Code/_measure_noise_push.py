import sys, numpy as np
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
SW=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stand_work_clip.npz'
qw=np.load(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\q_rest_work.npy')
def run(sigma, push=6.0, prob=0.03, n_ep=20, seed=0):
    rng=np.random.default_rng(seed); env=RoxyTrackEnv(); r=env.ensure_reflex(True,True)
    r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
    env._cache.clear(); env.set_clip(SW); sv=[]
    for e in range(n_ep):
        env.reset(frame=0); n=0
        for k in range(150):
            if push>0 and rng.random()<prob:
                j=rng.uniform(-1,1,2)*push; env.d.qvel[0]+=j[0]/96.74; env.d.qvel[2]+=j[1]/96.74
            env.step(np.clip(qw+rng.normal(0,sigma,48),env.lo,env.hi)); n+=1
            if env.d.qpos[1]<0.6: break
        sv.append(n/30.0)
    return round(float(np.mean(sv)),2), round(float(np.std(sv)),2)
print("sigma with pushes 6N p=.03:")
for s in (0.0,0.0003,0.0005,0.001,0.002):
    print("  sigma %.4f: surv %.2f±%.2f"%(s,*run(s)), flush=True)
