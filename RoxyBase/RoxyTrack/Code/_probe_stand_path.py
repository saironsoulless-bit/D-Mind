import sys, os
HERE=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,HERE)
import roxy_model
roxy_model.POS_XML=os.path.join(HERE,'roxy_track_v3_g1gain.xml')
import numpy as np, torch
from track_env import RoxyTrackEnv
from bc_train_fast import Policy
BC=os.path.join(os.path.dirname(HERE),'Data','bc')
ck=torch.load(os.path.join(BC,'ppo_vel_g1gain_stand.pt'),weights_only=False)
pol=Policy(ck['obs_dim'],ck['act_dim'],256); pol.load_state_dict({k:v for k,v in ck['state_dict'].items() if not k.startswith('log_std')},strict=False); pol.eval()
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
env._cache.clear(); env.set_clip(os.path.join(BC,'stand_work_clip.npz')); env.reset(frame=0)
lf=env.m.body('Left_Foot').id; rf=env.m.body('Right_Foot').id; hips=env.m.body('Hips').id
for k in range(45):
    with torch.no_grad(): a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
    env.step(np.clip(a,env.lo,env.hi))
    if k%5==0 or k==44:
        print('k %2d t %.2f | root xyz %s | Lfoot %s Rfoot %s | vfwd %.2f vx %.2f | tilt %.1f'%(k,k/30,np.round(env.d.qpos[:3],3),np.round(env.d.xpos[lf],3),np.round(env.d.xpos[rf],3),float(env.d.qvel[0]) if False else 0,float(env.d.qvel[0]),env.model_state()[2]))
