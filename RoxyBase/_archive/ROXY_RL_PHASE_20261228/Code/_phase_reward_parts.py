import sys, os
HERE=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,HERE)
import numpy as np, torch
import ppo_vel_shape as P
P.W_VEL=1.0; P.W_UP=0.6; P.W_GAIT=1.0; P.W_LIFT=1.5; P.W_DS=0.4; P.W_SHUF=0.25; P.W_COM=0.5; P.COM_MODE='pen'; P.GAIT_MODE='phase'; P.PHASE_T=1.0; P.V_TARGET=0.3; P.LIFT_TARGET=0.05; P.LIFT_SIGMA=0.025; P.EP_CAP=450
import roxy_model
roxy_model.POS_XML=os.path.join(HERE,'roxy_track_v3_g1gain_sole.xml')
from track_env import RoxyTrackEnv
from bc_train_fast import Policy
BC=os.path.join(os.path.dirname(HERE),'Data','bc')
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
rows=[{'clip_id':'stand_work','npz':os.path.join(BC,'stand_work_clip_15s.npz'),'dataset':'SOMA'}]
roll=P.ShapedRoll(env,rows,np.random.default_rng(0))
for name,ckf in (('phase-final','ppo_vel_shape_3a.pt'),('stage2e','ppo_vel_shape_2e_ck200k.pt')):
    ck=torch.load(os.path.join(BC,ckf),weights_only=False)
    pol=Policy(ck['obs_dim'],ck['act_dim'],ck.get('hidden',256)); pol.load_state_dict({k:v for k,v in ck['state_dict'].items() if k!='log_std'},strict=False); pol.eval()
    ob=roll.reset(rows)
    acc={k:0.0 for k in ('r_vel','r_up','r_gait','r_lift','r_ds','r_shuf','r_com','alive')}; n=0; tot=0.0
    for k in range(450):
        with torch.no_grad(): a=pol(torch.as_tensor(ob[None],dtype=torch.float32)).numpy()[0]
        ob,rew,term,trunc,info=roll.step(np.clip(a,env.lo,env.hi)); n+=1; tot+=rew
        for kk in acc: acc[kk]+=info[kk]
        if term or trunc: break
    print('%s: n=%d mean rew %.3f'%(name,n,tot/n))
    print('   parts:', {kk: round(acc[kk]/n,3) for kk in acc})
