import sys, json
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
from eval_ramp import load_policy, run_episode
cands=json.load(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stable_candidates_v2.json'))['selected_clips']
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
def kind(cid):
    s=cid.lower(); return 'sideway' if 'sideway' in s else ('back' if 'walk-back' in s else 'forward')
out={}
for name,path in (('ppo_walk@200k',r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\ppo_walk_ck1400k.pt'),
                  ('BC+DAgger',r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\bc_policy.pt'),
                  ('adapt_ck1400k',r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\ppo_adapt_ck1400k.pt')):
    p,_=load_policy(path); rng=np.random.default_rng(11); rows=[]
    for c in cands:
        env._cache.clear(); env.set_clip(c['npz']); T=env.T
        for e in range(50):
            f0=int(rng.integers(0,max(1,T-2)))
            x=run_episode(env,p,c['npz'],f0)
            rows.append(dict(surv=x['surv_s'],dx=x['root_disp'],rdx=x['ref_disp'],frozen=x['frozen'],
                             ratio=(x['ref_frac'] if x['ref_frac'] is not None else None),kind=kind(c['clip_id'])))
    L=[x for x in rows if x['surv']>=1.5]
    R=[x['ratio'] for x in L if x['ratio'] is not None]
    def st(sub):
        rr=[x['ratio'] for x in sub if x['ratio'] is not None]
        return dict(n=len(sub), med_ratio=round(float(np.median(rr)),2) if rr else None,
                    frac_ge_05=round(float(np.mean(np.array(rr)>=0.5)),2) if rr else None,
                    med_dx=round(float(np.median([x['dx'] for x in sub])),2) if sub else None) if sub else None
    o=dict(n_all=len(rows), n_long=len(L), frozen=sum(1 for x in rows if x['frozen']),
           frozen_frac=round(sum(1 for x in rows if x['frozen'])/len(rows),3),
           all_long=st(L), forward=st([x for x in L if x['kind']=='forward']),
           back=st([x for x in L if x['kind']=='back']), sideway=st([x for x in L if x['kind']=='sideway']),
           ref_disp_median=round(float(np.median([x['rdx'] for x in L])),3) if L else None,
           ref_disp_lt02_frac=round(float(np.mean([x['rdx']<0.2 for x in L])),2) if L else None)
    out[name]=o; print(name, json.dumps(o), flush=True)
json.dump(out,open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\eval_init_rootprogress.json','w'),indent=1)
