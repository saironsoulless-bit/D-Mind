import sys, os
HERE=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,HERE)
import numpy as np, torch
import ppo_vel_shape as P
P.W_VEL=1.0; P.W_UP=0.6; P.W_GAIT=1.0; P.W_LIFT=1.5; P.W_DS=0.4; P.W_SHUF=0.25; P.W_COM=0.5; P.W_ALIVE=0.5
P.GAIT_MODE='phase'; P.PHASE_T=1.0; P.V_TARGET=0.3; P.LIFT_TARGET=0.05; P.LIFT_SIGMA=0.025; P.EP_CAP=450
P.COM_MODE='onesided'; P.VEL_PROG=True; P.W_PROG=0.4; P.W_LOCK=0.6; P.W_YAW_RATE=0.15; P.W_STALL=0.25; P.W_SLIDE=0.8
from track_env import RoxyTrackEnv
from bc_train_fast import Policy
BC=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc'
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
rows=[{'clip_id':'stand_work','npz':os.path.join(BC,'stand_work_clip_15s.npz'),'dataset':'SOMA'}]
pol=Policy(219,48,256); ck=torch.load(os.path.join(BC,'ppo_vel_shape_3j.pt'),weights_only=False)
pol.load_state_dict({k:v for k,v in ck['state_dict'].items() if k!='log_std'},strict=False); pol.eval()
roll=P.ShapedRoll(env,rows,np.random.default_rng(0)); ob=roll.reset(rows)
seq=[]
for k in range(200):
    with torch.no_grad(): a=pol(torch.as_tensor(ob[None],dtype=torch.float32)).numpy()[0]
    ob,rew,term,trunc,info=roll.step(np.clip(a,env.lo,env.hi))
    seq.append('L' if (info['lc'] and not info['rc']) else ('R' if (info['rc'] and not info['lc']) else '.'))
    if term or trunc: break
print('seq', ''.join(seq))
print('n_alt', roll.n_alt, 'n_alt_filt', roll.n_alt_filt)
