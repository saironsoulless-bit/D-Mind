import sys, json, os
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, torch
from torque_env import TorqueEnv
from bc_train_fast import Policy
from ppo_torque_vel import TorqueVelRoll
from eval_vel import load_pol
BC=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc'
env=TorqueEnv(); env.n_substeps=128; env.m.opt.timestep=env.dt_ctrl/128
r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
gpol,_=load_pol(os.path.join(BC,'gate_policy.pt'))
cands=json.load(open(os.path.join(BC,'stable_candidates_v2.json'),encoding='utf-8'))['selected_clips']
rows=[{'clip_id':c['clip_id'],'npz':c['npz'],'dataset':c['dataset']} for c in cands]
rng=np.random.default_rng(7)
roll=TorqueVelRoll(env,rows,rng,gpol,gpol,env.kp_pd,env.kd_pd,env.max_tau)
sv=[];vf=[];gc=[]
for i in range(21):
    ob=roll.reset([rows[i%len(rows)]]); vv=[]; n=0
    while True:
        ob,rew,term,trunc,info=roll.step(np.zeros(48),ob); vv.append(info['vfwd']); n+=1
        if term or trunc: break
    sv.append(n/30); vf.append(np.mean(vv)); gc.append(info['gait_cycle'])
print('BASELINE torque-PD gate (residual=0), 21 clips: surv %.2f | vfwd %.3f | gait_cycle_frac %.2f'%(np.mean(sv),np.mean(vf),np.mean(gc)))
print('gt2 (surv>2s): %d/21'%sum(1 for s in sv if s>2.0))
