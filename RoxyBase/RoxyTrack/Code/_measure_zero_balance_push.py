import sys, json
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
SW=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stand_work_clip.npz'
qw=np.load(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\q_rest_work.npy')
for push,prob in ((0.0,0.0),(6.0,0.03),(6.0,0.06),(10.0,0.03)):
    for seed in (0,1,2):
        env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
        rng=np.random.default_rng(seed); env._cache.clear(); env.set_clip(SW); env.reset(frame=0); sv=[]; hmin=[]
        for e in range(20):
            env.reset(frame=0); n=0; hm=9
            for k in range(150):
                if rng.random()<prob:
                    j=rng.uniform(-1,1,2)*push
                    env.d.qvel[0]+=j[0]/96.74; env.d.qvel[2]+=j[1]/96.74
                env.step(np.clip(qw,env.lo,env.hi)); n+=1; hm=min(hm,float(env.d.qpos[1]))
                if env.d.qpos[1]<0.6: break
            sv.append(n/30.0); hmin.append(hm)
        if seed==0: print("push %.0f p=%.2f -> zero-policy(const q_work) surv %.2f±%.2f  (hmin mean %.3f)"%(push,prob,np.mean(sv),np.std(sv),np.mean(hmin)), flush=True)
        else: print("   seed %d: %.2f±%.2f"%(seed,np.mean(sv),np.std(sv)), flush=True)
