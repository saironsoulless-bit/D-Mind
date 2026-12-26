import sys, json, os
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, torch
from track_env import RoxyTrackEnv
BC=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc'
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
from eval_vel import load_pol
pol,ck=load_pol(BC+r'\gate_policy.pt')
cands=json.load(open(BC+r'\stable_candidates_v2.json',encoding='utf-8'))['selected_clips']
def run(ci,f0,vel_mode):
    c=cands[ci]; env._cache.clear(); env.set_clip(c['npz']); T=env.T
    env.reset(frame=f0)
    if vel_mode:
        Q=env.Q; dt=1/30
        t1=min(f0+1,T-1); t0=max(f0-1,0)
        qd=(Q[t1][7:]-Q[t0][7:])/((t1-t0)*dt)
        env.d.qvel[6:]=qd
        env.mj.mj_forward(env.m, env.d)
    sv=0
    for k in range(150):
        with torch.no_grad(): a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a,env.lo,env.hi)); sv+=1
        if env.d.qpos[1]<0.6: break
    return sv/30
for ci in (0,5,10):
    for f0 in (30,90,150):
        a=run(ci,f0,False); b=run(ci,f0,True)
        print('clip %2d f0 %3d: qvel joints=0 -> surv %.2f | qvel from ref -> surv %.2f'%(ci,f0,a,b), flush=True)
