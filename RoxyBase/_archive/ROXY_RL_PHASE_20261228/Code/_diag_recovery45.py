import sys, os
HERE=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,HERE)
import numpy as np, torch
import ppo_vel_shape as P
P.W_VEL=1.0; P.W_UP=0.6; P.W_GAIT=1.0; P.W_LIFT=1.5; P.W_DS=0.4; P.W_SHUF=0.25; P.W_COM=0.5; P.W_ALIVE=0.5
P.GAIT_MODE='phase'; P.PHASE_T=1.0; P.V_TARGET=0.3; P.LIFT_TARGET=0.05; P.LIFT_SIGMA=0.025; P.EP_CAP=450
P.COM_MODE='onesided'; P.VEL_PROG=True; P.W_PROG=0.4; P.W_LOCK=0.6; P.W_YAW_RATE=0.15; P.W_STALL=0.25
P.W_SLIDE=0.8; P.SLIDE_VTH=0.2; P.SOFT_TERM=True; P.PUSH_ON=True; P.W_REC=0.4; P.SOFT_TILT=45.0
from track_env import RoxyTrackEnv
from bc_train_fast import Policy
BC=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc'
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
rows=[{'clip_id':'stand_work','npz':os.path.join(BC,'stand_work_clip_15s.npz'),'dataset':'SOMA'}]
for name,path in (('recovery_run.pt','recovery_run.pt'),('stage2e','ppo_vel_shape_2e_ck200k.pt')):
    ck=torch.load(os.path.join(BC,path),weights_only=False)
    pol=Policy(ck['obs_dim'],ck['act_dim'],ck.get('hidden',256)); pol.load_state_dict({k:v for k,v in ck['state_dict'].items() if k!='log_std'},strict=False); pol.eval()
    for ep in range(4):
        roll=P.ShapedRoll(env,rows,np.random.default_rng(ep)); ob=roll.reset(rows)
        serie=[]; n=0; rec=None
        while True:
            with torch.no_grad(): a=pol(torch.as_tensor(ob[None],dtype=torch.float32)).numpy()[0]
            ob,rew,term,trunc,info=roll.step(np.clip(a,env.lo,env.hi)); n+=1
            serie.append(round(float(info['tilt']),1))
            if term or trunc: break
        print('%-12s ep %d surv %.2f term %s | push %s'%(name,ep,n/30,term,[(p['t'],p['amp'],p['peak'],p.get('recovered')) for p in roll.push_log]))
        print('   tilt every .5s after push:', [serie[i] for i in range(0,min(len(serie),n),15)][-14:])
