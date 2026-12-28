import sys, os
HERE=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,HERE)
import numpy as np, torch
import ppo_vel_shape as P
import roxy_model
roxy_model.POS_XML=os.path.join(HERE,'roxy_track_v3_g1gain_sole.xml')
from track_env import RoxyTrackEnv
from bc_train_fast import Policy
BC=os.path.join(os.path.dirname(HERE),'Data','bc')
P.W_VEL=1.0; P.W_UP=0.6; P.W_GAIT=1.0; P.W_LIFT=1.5; P.W_DS=0.4; P.W_SHUF=0.25; P.W_COM=0.5
P.GAIT_MODE='phase'; P.PHASE_T=1.0; P.V_TARGET=0.2; P.LIFT_TARGET=0.05; P.LIFT_SIGMA=0.025; P.EP_CAP=450; P.W_ALIVE=0.5
P.COM_MODE='onesided'; P.W_HEAD=0.5
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
rows=[{'clip_id':'stand_work','npz':os.path.join(BC,'stand_work_clip_15s.npz'),'dataset':'SOMA'}]
def eff(ckf):
    ck=torch.load(os.path.join(BC,ckf),weights_only=False)
    pol=Policy(ck['obs_dim'],ck['act_dim'],ck.get('hidden',256)); pol.load_state_dict({k:v for k,v in ck['state_dict'].items() if k!='log_std'},strict=False); pol.eval()
    roll=P.ShapedRoll(env,rows,np.random.default_rng(0)); ob=roll.reset(rows)
    tot=0; n=0; hd=0; vf=[]
    for k in range(450):
        with torch.no_grad(): a=pol(torch.as_tensor(ob[None],dtype=torch.float32)).numpy()[0]
        ob,rew,term,trunc,info=roll.step(np.clip(a,env.lo,env.hi)); tot+=rew; n+=1; hd+=info['r_heading']; vf.append(info['vfwd'])
        if term or trunc: break
    return n/30, float(np.mean(vf)), tot/n, hd/n
for ckf in ('ppo_vel_shape_3a.pt','ppo_vel_shape_3e.pt','ppo_vel_shape_3d_ck301k.pt','ppo_vel_shape_3d.pt'):
    s,v,rw,h=eff(ckf); print('%-30s surv %5.2f vfwd %+.3f rew(with heading .5) %.3f heading %.2f'%(ckf,s,v,rw,h))
