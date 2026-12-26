import sys, os
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, torch
from torque_env import TorqueEnv
from eval_vel import load_pol
BC=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc'
pol,ck=load_pol(BC+r'\gate_policy.pt')
env=TorqueEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
env._cache.clear(); env.set_clip(BC+r'\stand_work_clip.npz'); env.reset(frame=0)
sv=0
for k in range(150):
    with torch.no_grad(): a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
    env.step_tau(np.zeros(48), target=np.clip(a,env.lo,env.hi)); sv+=1
    if env.d.qpos[1]<0.6: break
print('TORQUE env + per-substep PD(target=gate): stand surv %.2f s h_end %.3f'%(sv/30,env.d.qpos[1]))
cands=__import__('json').load(open(BC+r'\stable_candidates_v2.json',encoding='utf-8'))['selected_clips']
for ci in (0,5):
    env._cache.clear(); env.set_clip(cands[ci]['npz']); env.reset(frame=30); sv=0
    for k in range(150):
        with torch.no_grad(): a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
        env.step_tau(np.zeros(48), target=np.clip(a,env.lo,env.hi)); sv+=1
        if env.d.qpos[1]<0.6: break
    print('TORQUE env PD walk clip %d: surv %.2f s'%(ci,sv/30))
