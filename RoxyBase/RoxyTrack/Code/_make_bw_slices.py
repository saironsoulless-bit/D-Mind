import sys, json, os
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, torch
from track_env import RoxyTrackEnv
from eval_balance_work import load_ckpt, eval_actor
from balance_work import Q_WORK
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
base=np.load(Q_WORK)
BC=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc'
zs0=eval_actor(env,None,base,n_ep=50,push=0.0); zs6=eval_actor(env,None,base,n_ep=50,push=6.0,prob=0.03)
slices=[]
for nm,step in (('balance_work_ck51k.pt',51200),('balance_work_ck102k.pt',102400),('balance_work_ck153k.pt',153600),('balance_work.pt',198656)):
    ra,b=load_ckpt(os.path.join(BC,nm))
    e0=eval_actor(env,ra,b,n_ep=50,push=0.0); e6=eval_actor(env,ra,b,n_ep=50,push=6.0,prob=0.03)
    slices.append(dict(step=step,ckpt=nm,learned=e0,learned_push=e6,zero_push=zs6))
    print('step %6d %-22s learned %.2f±%.2f frac %.2f dev %.5f | push6 %.2f±%.2f frac %.2f | zero_push %.2f±%.2f frac %.2f'%(
        step,nm,e0['surv_mean'],e0['surv_std'],e0['frac_ge_4s'],e0['dev_sq'],e6['surv_mean'],e6['surv_std'],e6['frac_ge_4s'],zs6['surv_mean'],zs6['surv_std'],zs6['frac_ge_4s']), flush=True)
json.dump(dict(slices=slices, zero_no_push=zs0, zero_push=zs6), open(os.path.join(BC,'balance_work_slices.json'),'w'), indent=1)
print('saved balance_work_slices.json')
