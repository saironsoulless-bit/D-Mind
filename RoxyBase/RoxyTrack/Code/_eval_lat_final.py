import sys, json, os, numpy as np, torch
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from eval_ramp import load_policy, eval_set, eval_stand_work
ROOT=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'; BC=os.path.join(ROOT,'Data','bc')
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
cands=json.load(open(os.path.join(BC,'stable_candidates_v2.json'),encoding='utf-8'))['selected_clips']
for nm in ('ppo_lat.pt','ppo_lat_ck301k.pt'):
    pol,ck=load_policy(os.path.join(BC,nm))
    ev=eval_set(env,pol,cands,n_ep=50); s=ev['summary']; st=eval_stand_work(env,pol,n_ep=50)
    print('%s step %s | WALKING %.3f guard %.3f gait %.3f surv %.2f±%.2f MPJPE %.3f flight %.3f frozen %d | lat_frac_pos %s lat_margin_mean %s | STAND %.2f frac %.2f'%(
        nm,ck.get('global_step'),s['walking_survival'],s['walking_survival_guard'],s['gait_cycle_frac'],s['surv_mean'],s['surv_std'],s['mpjpe_mean'],s['flight_mean'],s['frozen_episodes'],s.get('lat_frac_pos_mean'),s.get('lat_margin_mean'),st['surv_mean'],st['frac_ge_4s']), flush=True)
    json.dump(dict(walk=ev,stand=st),open(os.path.join(BC,'ppo_lat_eval_%s.json'%nm.replace('.pt','')),'w'),indent=1)
