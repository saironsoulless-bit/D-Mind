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
p,ck=load_policy(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\ppo_work_ck200k.pt')
rng=np.random.default_rng(5); rows=[]
for c in disp:
    env._cache.clear(); env.set_clip(c['npz']); T=env.T
    for e in range(12):
        f0=int(rng.integers(0,max(1,T-2))); x=run_episode(env,p,c['npz'],f0)
        rows.append(dict(clip=c['clip_id'],f0=f0,surv=x['surv_s'],mp=x['mpjpe'],walk=x['walk_ok'],gait=x.get('gait_cycle',False),dx=x['root_disp'],rdx=x['ref_disp']))
L=[x for x in rows if x['surv']>=1.5 and x['rdx']>=0.2]; L.sort(key=lambda x:x['surv'])
W=[x for x in rows if x['walk']]; W.sort(key=lambda x:x['surv'])
best=W[-1] if W else None; med=L[len(L)//2] if L else None
print("n_eps",len(rows),"long",len(L),"walk_ok",len(W)); print("BEST",best); print("MED",med)
for x in L[-5:]: print("  surv %.2f mp %.3f walk %s dx %.2f/%.2f %s f0=%d"%(x['surv'],x['mp'],x['walk'],x['dx'],x['rdx'],x['clip'][-32:],x['f0']))
json.dump({'best':best,'median':med},open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\gif_work200k_pick.json','w'),indent=1)
