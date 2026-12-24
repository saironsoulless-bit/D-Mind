import sys, json
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
from eval_ramp import load_policy, run_episode
cands=json.load(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stable_candidates_v2.json'))['selected_clips']
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
p,_=load_policy(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\ppo_walk_ck1101k.pt')
for c in cands[:3]:
    env._cache.clear(); env.set_clip(c['npz']); T=env.T
    print(c['dataset'], c['clip_id'][-36:], 'T',T,'Q0 root',np.round(env.Q[0][0:3],3),'Q10',np.round(env.Q[10][0:3],3),'Q60',np.round(env.Q[60][0:3],3))
    ep=run_episode(env,p,c['npz'],0)
    print('  ',ep)
    d=np.load(c['npz'],allow_pickle=True)
    print('   root_pos npz [0]',np.round(np.asarray(d['root_pos'])[0],3),'[60]',np.round(np.asarray(d['root_pos'])[60],3) if len(d['root_pos'])>60 else None)
