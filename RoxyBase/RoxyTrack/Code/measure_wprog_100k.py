import sys, json
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
from eval_ramp import load_policy, run_episode
cands=json.load(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stable_candidates_v2.json'))['selected_clips']
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
def kind(cid):
    s=cid.lower(); return 'sideway' if 'sideway' in s else ('back' if 'walk-back' in s else 'forward')
for name,path in (('start ppo_walk@200k',r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\ppo_walk_ck1400k.pt'),
                  ('root-prog run 100k',r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\ppo_wp_ck1601k.pt')):
    p,_=load_policy(path); rng=np.random.default_rng(11); rows=[]
    for c in cands:
        env._cache.clear(); env.set_clip(c['npz']); T=env.T
        for e in range(50):
            f0=int(rng.integers(0,max(1,T-2)))
            x=run_episode(env,p,c['npz'],f0)
            rows.append(dict(surv=x['surv_s'],dx=x['root_disp'],rdx=x['ref_disp'],frozen=x['frozen'],
                             ratio=(x['ref_frac'] if x['ref_frac'] is not None else None),kind=kind(c['clip_id'])))
    L=[x for x in rows if x['surv']>=1.5]
    rr=np.array([x['ratio'] for x in L if x['ratio'] is not None])
    print("%-24s long %3d frozen %d  med_dx %.3f (fwd %.3f)  frac dx>=0.25 %.2f  med_ratio %.2f  frac>=0.5 %.2f  med_ref_dx %.3f"%(
        name,len(L),sum(1 for x in rows if x['frozen']),
        np.median([x['dx'] for x in L]), np.median([x['dx'] for x in L if x['kind']=='forward']),
        np.mean(np.array([x['dx'] for x in L])>=0.25), np.median(rr), np.mean(rr>=0.5), np.median([x['rdx'] for x in L])), flush=True)
    if 'root-prog' in name:
        print("   forward only: med_dx %.3f med_ratio %.2f frac_ratio>=0.5 %.2f"%(
            np.median([x['dx'] for x in L if x['kind']=='forward']),
            np.median([x['ratio'] for x in L if x['kind']=='forward' and x['ratio'] is not None]),
            np.mean(np.array([x['ratio'] for x in L if x['kind']=='forward' and x['ratio'] is not None])>=0.5)))
