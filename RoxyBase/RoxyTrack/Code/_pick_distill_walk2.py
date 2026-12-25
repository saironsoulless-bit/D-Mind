import sys, json, os, numpy as np
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from eval_ramp import load_policy, run_episode
ROOT=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'; BC=os.path.join(ROOT,'Data','bc')
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
pol,_=load_policy(os.path.join(BC,'distill_policy.pt'))
cands=json.load(open(os.path.join(BC,'stable_candidates_v2.json'),encoding='utf-8'))['selected_clips']
rng=np.random.default_rng(11); ok=[]; allrows=[]
for c in cands:
    env._cache.clear(); env.set_clip(c['npz']); T=env.T
    for e in range(50):
        f0=int(rng.integers(0,max(1,T-2))); x=run_episode(env,pol,c['npz'],f0)
        row=dict(clip=c['clip_id'],f0=f0,surv=x['surv_s'],mp=x['mpjpe'],walk=x['walk_ok'],gait=x.get('gait_cycle',False),dx=x['root_disp'],rdx=x['ref_disp'])
        allrows.append(row)
        if x['walk_ok']: ok.append(row)
print('walk_ok found:',len(ok),'of',len(allrows))
import collections
print(collections.Counter(x['clip'][-40:] for x in ok))
mv=[x for x in ok if x['rdx']>=0.2]
print('moving-ref walk_ok:',len(mv))
for x in mv[:10]: print('  ',x)
json.dump(dict(all_ok=ok,moving=mv,all=allrows),open(os.path.join(BC,'distill_walk_pick.json'),'w'),indent=1)
