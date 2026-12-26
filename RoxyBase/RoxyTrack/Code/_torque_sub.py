import sys, os
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, torch
from torque_env import TorqueEnv
from eval_vel import load_pol
BC=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc'
pol,ck=load_pol(BC+r'\gate_policy.pt')
for sub in (32,64,128,256,512):
    env=TorqueEnv(); env.n_substeps=sub; env.m.opt.timestep=env.dt_ctrl/sub
    r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
    env._cache.clear(); env.set_clip(BC+r'\stand_work_clip.npz'); env.reset(frame=0)
    sv=0
    for k in range(150):
        with torch.no_grad(): a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
        env.step_tau(np.zeros(48), target=np.clip(a,env.lo,env.hi)); sv+=1
        if env.d.qpos[1]<0.6 or not np.isfinite(env.d.qpos).all(): break
    print('substeps %3d dt %.4f ms: stand surv %.2f s finite %s h %.3f'%(sub,1000*env.m.opt.timestep,sv/30,bool(np.isfinite(env.d.qpos).all()),env.d.qpos[1]), flush=True)
