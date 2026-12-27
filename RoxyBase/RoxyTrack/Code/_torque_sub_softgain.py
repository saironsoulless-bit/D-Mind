import sys, os
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, torch
from torque_env import TorqueEnv
from bc_train_fast import Policy
BC=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc'
ck=torch.load(os.path.join(BC,'gate_policy.pt'),weights_only=False)
gpol=Policy(219,48,256); gpol.load_state_dict({k:v for k,v in ck['state_dict'].items() if k!='log_std'},strict=False); gpol.eval()
for sub in (16,32,64,128):
    env=TorqueEnv(torque_xml=os.path.join(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code','roxy_track_v3_torque_sole.xml'), gains_xml=os.path.join(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code','roxy_track_v3_g1gain_sole.xml'))
    env.n_substeps=sub; env.m.opt.timestep=env.dt_ctrl/sub
    r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
    env._cache.clear(); env.set_clip(os.path.join(BC,'stand_work_clip.npz')); env.reset(frame=0)
    n=0
    for k in range(150):
        with torch.no_grad(): a=gpol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
        env.step_tau(np.zeros(48), target=np.clip(a,env.lo,env.hi)); n+=1
        if env.d.qpos[1]<0.6 or not np.isfinite(env.d.qpos).all(): break
    print('substeps %3d: PD-gate stand %.2f s finite %s'%(sub,n/30,bool(np.isfinite(env.d.qpos).all())), flush=True)
