import sys, os
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, torch, mujoco
from track_env import RoxyTrackEnv
from eval_vel import load_pol
BC=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc'
pol,ck=load_pol(BC+r'\gate_policy.pt')
# original position env
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
env._cache.clear(); env.set_clip(BC+r'\stand_work_clip.npz'); env.reset(frame=0)
sv=0
for k in range(150):
    with torch.no_grad(): a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
    env.step(np.clip(a,env.lo,env.hi)); sv+=1
    if env.d.qpos[1]<0.6: break
print('POSITION env gate stand: surv %.2f s h_end %.3f'%(sv/30,env.d.qpos[1]))
# compare one step torques: what does position env apply?
print('position: nu',env.nu,'gain first',env.m.actuator_gainprm[0,0],'damp',env.m.actuator_biasprm[0,2])
print('pos env dt',env.m.opt.timestep,'reflex on',env._reflex.enabled)
# torque env with same state
from torque_env import TorqueEnv
env2=TorqueEnv(); r2=env2.ensure_reflex(True,True); r2.spring*=0.3; r2.damper*=0.3; r2.vest_k*=0.3
env2._cache.clear(); env2.set_clip(BC+r'\stand_work_clip.npz'); env2.reset(frame=0)
print('start q equal:', np.abs(env2.d.qpos-env.d.qpos).max(), 'env2 nsub', env2.n_substeps)
sv=0
for k in range(150):
    with torch.no_grad(): a=pol(torch.as_tensor(env2.obs()[None],dtype=torch.float32)).numpy()[0]
    env2.step_tau(env2.pd_torque(np.clip(a,env2.lo,env2.hi))); sv+=1
    if env2.d.qpos[1]<0.6: break
print('TORQUE env PD-emul stand: surv %.2f s h_end %.3f'%(sv/30,env2.d.qpos[1]))
