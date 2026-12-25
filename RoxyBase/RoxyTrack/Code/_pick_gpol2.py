import sys, json, os, numpy as np
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from eval_ramp import load_policy, run_episode
ROOT=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'; BC=os.path.join(ROOT,'Data','bc')
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
pol,_=load_policy(os.path.join(BC,'gate_policy.pt'))
cands=json.load(open(os.path.join(BC,'stable_candidates_v2.json'),encoding='utf-8'))['selected_clips']
cls=json.load(open(os.path.join(BC,'candidates_v3_classified.json'),encoding='utf-8'))
disp={c['clip_id'] for c in cls['clips'] if c['class_win']=='displacement'}
disp=[c for c in cands if c['clip_id'] in disp]
rng=np.random.default_rng(5); rows=[]
for c in disp:
    env._cache.clear(); env.set_clip(c['npz']); T=env.T
    for e in range(12):
        f0=int(rng.integers(0,max(1,T-2))); x=run_episode(env,pol,c['npz'],f0)
        rows.append(dict(clip=c['clip_id'],f0=f0,surv=x['surv_s'],mp=x['mpjpe'],walk=x['walk_ok'],gait=x.get('gait_cycle',False),dx=x['root_disp'],rdx=x['ref_disp']))
L=sorted([x for x in rows if x['surv']>=1.5 and x['rdx']>=0.2], key=lambda x:x['surv'])
W=sorted([x for x in rows if x['walk'] and x['rdx']>=0.2], key=lambda x:-x['surv'])
print('L (long moving):'); 
for x in L: print('  ',x['surv'],x['mp'],x['walk'],x['clip'][-28:],x['f0'])
non_walk=[x for x in L if not x['walk']]
med=non_walk[len(non_walk)//2] if non_walk else (L[0] if L else None)
print('CHOSEN MED (non-walk long):',med)
json.dump(dict(best=W[0] if W else None,median=med),open(os.path.join(BC,'gif_gpol_pick2.json'),'w'),indent=1)
