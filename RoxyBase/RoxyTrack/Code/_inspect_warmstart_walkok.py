import sys, json, numpy as np, torch
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from eval_ramp import load_policy, run_episode
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
pol,ck=load_policy(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\balance_work_baked.pt')
cands=json.load(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stable_candidates_v2.json'))['selected_clips']
rng=np.random.default_rng(11); ok=[]
for c in cands:
    env._cache.clear(); env.set_clip(c['npz']); T=env.T
    for e in range(50):
        f0=int(rng.integers(0,max(1,T-2))); x=run_episode(env,pol,c['npz'],f0)
        if x['walk_ok']: ok.append((c['clip_id'][-46:],f0,x))
print('walk_ok',len(ok))
for nm,f0,x in ok[:6]:
    print(' ',nm,'f0',f0,'surv %.2f mpjpe %.3f flight %.3f ncon %.2f dx %.3f/%.3f cos %.2f gait %s'%(x['surv_s'],x['mpjpe'],x['flight'],x['ncon_pol'],x['root_disp'],x['ref_disp'],x.get('root_cos_dir',-9) if 'root_cos_dir' in x else float('nan'),x.get('gait_cycle')))
print('keys of run_episode result:', list(ok[0][2].keys()) if ok else '')
# also: does constant policy actually walk or just fall forward? measure velocity direction of root over episode for one ok episode
