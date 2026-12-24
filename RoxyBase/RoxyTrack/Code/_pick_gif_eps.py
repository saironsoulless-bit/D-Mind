import sys, json
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from eval_ramp import load_policy, run_episode
from track_env import RoxyTrackEnv
cands=json.load(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stable_candidates_v2.json'))['selected_clips']
cls=json.load(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\candidates_v3_classified.json',encoding='utf-8'))
disp_ids={c['clip_id'] for c in cls['clips'] if c['class_win']=='displacement'}
disp=[c for c in cands if c['clip_id'] in disp_ids]
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
p,ck=load_policy(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\ppo_arep.pt')
rng=np.random.default_rng(5); rows=[]
for c in disp:
    env._cache.clear(); env.set_clip(c['npz']); T=env.T
    for e in range(12):
        f0=int(rng.integers(0,max(1,T-2)))
        x=run_episode(env,p,c['npz'],f0)
        rows.append(dict(clip=c['clip_id'],f0=f0,surv=x['surv_s'],mp=x['mpjpe'],walk=x['walk_ok'],frz=x['frozen'],gait=x.get('gait_cycle',False),dx=x['root_disp'],rdx=x['ref_disp']))
L=[x for x in rows if x['surv']>=1.5]
print("displacement clips n=%d, eps=%d, LONG(surv>=1.5)=%d, walk_ok=%d, gait=%d"%(len(disp),len(rows),len(L),sum(1 for x in rows if x['walk']),sum(1 for x in rows if x['gait'])))
L.sort(key=lambda x:x['surv'])
med=L[len(L)//2] if L else rows[len(rows)//2]
best=sorted(L or rows,key=lambda x:-x['surv'])[0]
print("MEDIAN:",med); print("BEST:",best)
json.dump({'median':med,'best':best},open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\gif_arep100k_pick.json','w'),indent=1)
