import sys, json, os
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, torch
from torque_env import TorqueEnv
from eval_vel import load_pol
BC=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc'
env=TorqueEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
print('torque env: nu',env.nu,'max_tau hip %.0f knee %.0f ankle %.0f'%(env.max_tau[32],env.max_tau[35],env.max_tau[36]))
print('which act are hips/joints:', [j['name'] for j in env.r.joints][:3], env.r.joints[32]['name'])
pol,ck=load_pol(BC+r'\gate_policy.pt')
# stand clip
env._cache.clear(); env.set_clip(BC+r'\stand_work_clip.npz'); env.reset(frame=0)
sv=0; hs=[]
for k in range(150):
    with torch.no_grad(): a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
    tau=env.pd_torque(np.clip(a,env.lo,env.hi)); env.step_tau(tau); sv+=1; hs.append(float(env.d.qpos[1]))
    if env.d.qpos[1]<0.6: break
print('PD-emul gate on STAND: surv %.2f s h_min %.3f'%(sv/30,min(hs)))
# walk clips
cands=json.load(open(BC+r'\stable_candidates_v2.json',encoding='utf-8'))['selected_clips']
for ci in (0,5):
    env._cache.clear(); env.set_clip(cands[ci]['npz']); env.reset(frame=30)
    sv=0
    for k in range(150):
        with torch.no_grad(): a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
        tau=env.pd_torque(np.clip(a,env.lo,env.hi)); env.step_tau(tau); sv+=1
        if env.d.qpos[1]<0.6: break
    print('PD-emul gate on WALK clip %d: surv %.2f s'%(ci,sv/30))
