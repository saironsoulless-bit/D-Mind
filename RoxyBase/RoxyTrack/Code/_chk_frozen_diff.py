import sys, json
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
from eval_ramp import load_policy, run_episode
cands=json.load(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stable_candidates_v2.json'))['selected_clips']
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
p,_=load_policy(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\ppo_walk_ck1400k.pt')
rng=np.random.default_rng(11); fr=[]; long=0; own=[]
for c in cands:
    env._cache.clear(); env.set_clip(c['npz']); T=env.T
    for e in range(50):
        f0=int(rng.integers(0,max(1,T-2)))
        # как eval_ramp (с ET по mpjpe/tilt)
        x=run_episode(env,p,c['npz'],f0)
        if x['surv_s']>=1.5: long+=1
        if x['frozen']: fr.append((c['clip_id'],f0,x['surv_s'],x['root_disp'],x['ref_disp']))
print("eval_ramp-style: long %d / 1050, frozen %d"%(long,len(fr)))
print("  sample", fr[:3])
