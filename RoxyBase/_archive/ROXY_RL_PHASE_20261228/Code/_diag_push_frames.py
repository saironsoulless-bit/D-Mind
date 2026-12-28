import sys, os
HERE=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,HERE)
import numpy as np, torch
import ppo_vel_shape as P
P.W_VEL=1.0; P.W_UP=0.6; P.W_GAIT=1.0; P.W_LIFT=1.5; P.W_DS=0.4; P.W_SHUF=0.25; P.W_COM=0.5; P.W_ALIVE=0.5
P.GAIT_MODE='phase'; P.PHASE_T=1.0; P.V_TARGET=0.3; P.LIFT_TARGET=0.05; P.LIFT_SIGMA=0.025; P.EP_CAP=450
P.COM_MODE='onesided'; P.VEL_PROG=True; P.W_PROG=0.4; P.W_LOCK=0.6; P.W_YAW_RATE=0.15; P.W_STALL=0.25
P.W_SLIDE=0.8; P.SLIDE_VTH=0.2; P.SOFT_TERM=True; P.PUSH_ON=True; P.W_REC=0.4
from track_env import RoxyTrackEnv
from bc_train_fast import Policy
BC=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc'
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
rows=[{'clip_id':'stand_work','npz':os.path.join(BC,'stand_work_clip_15s.npz'),'dataset':'SOMA'}]
ck=torch.load(os.path.join(BC,'recovery_run.pt'),weights_only=False)
pol=Policy(ck['obs_dim'],ck['act_dim'],ck.get('hidden',256)); pol.load_state_dict({k:v for k,v in ck['state_dict'].items() if k!='log_std'},strict=False); pol.eval()
roll=P.ShapedRoll(env,rows,np.random.default_rng(0)); ob=roll.reset(rows)
n=0; pushed=False
while True:
    with torch.no_grad(): a=pol(torch.as_tensor(ob[None],dtype=torch.float32)).numpy()[0]
    had = roll.cur_push is not None
    ob,rew,term,trunc,info=roll.step(np.clip(a,env.lo,env.hi)); n+=1
    if roll.cur_push is not None or pushed:
        pushed=True
        print('k %3d t %.2f tilt %5.1f cmargin %+.3f h %.3f slide %.2f term %s'%(n, n/30, info['tilt'], info['cmargin'], info['h'], info['slide_v'], term))
    if term or trunc: print('END term',term,'t %.2f'%(n/30),'tilt %.1f cmargin %+.3f'%(info['tilt'],info['cmargin'])); break
    if n>400: break
