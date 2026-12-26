import sys, os
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, torch
from torque_env import TorqueEnv
from track_env import RoxyTrackEnv
from eval_vel import load_pol
BC=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc'
pol,ck=load_pol(BC+r'\gate_policy.pt')
# why start states differ: position env reset vs torque env reset
env=RoxyTrackEnv(); env._cache.clear(); env.set_clip(BC+r'\stand_work_clip.npz'); env.reset(frame=0)
env2=TorqueEnv(); env2._cache.clear(); env2.set_clip(BC+r'\stand_work_clip.npz'); env2.reset(frame=0)
d=env2.d.qpos-env.d.qpos
print('qpos diff at reset: max %.4f at idx %d'%(np.abs(d).max(), int(np.abs(d).argmax())))
print('root diff', d[:7], 'joints diff max', np.abs(d[7:]).max())
# substeps influence
for sub,mult in ((16,1),(16,4),(32,4),(64,8)):
    e=TorqueEnv(); e.n_substeps=sub; e.dt_ctrl=1/30; e.m.opt.timestep=e.dt_ctrl/sub
    r=e.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
    e._cache.clear(); e.set_clip(BC+r'\stand_work_clip.npz'); e.reset(frame=0)
    sv=0
    for k in range(150):
        with torch.no_grad(): a=pol(torch.as_tensor(e.obs()[None],dtype=torch.float32)).numpy()[0]
        e.step_tau(e.pd_torque(np.clip(a,e.lo,e.hi))); sv+=1
        if e.d.qpos[1]<0.6: break
    print('nsub %2d dt %.4fms: surv %.2f s (h %.3f)'%(sub,1000*e.m.opt.timestep,sv/30,e.d.qpos[1]), flush=True)
