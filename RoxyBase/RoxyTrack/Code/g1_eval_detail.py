import sys, json, os
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, torch
from g1_env import G1Env
from g1_ppo import MLP
BC=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc'
ck=torch.load(os.path.join(BC,'g1_ppo.pt'),weights_only=False)
env=G1Env(alpha=ck['alpha']); actor=MLP(ck['obs_dim'],ck['act_dim'],ck.get('hidden',256)); actor.load_state_dict(ck['state_dict']); actor.eval()
log=[]
for e in range(5):
    ob=env.reset(); v=[]; tl=[]; hh=[]; alt=0; last=None; lonly=0; ronly=0; xs=[]
    for k in range(150):
        with torch.no_grad(): a=actor(torch.as_tensor(ob[None],dtype=torch.float32)).numpy()[0]
        ob=env.step(a); i=env.info(); v.append(i['vfwd']); tl.append(i['tilt']); hh.append(i['h']); xs.append(env.d.qpos[0])
        lc,rc=env.foot_contacts()
        if lc and not rc: lonly+=1
        if rc and not lc: ronly+=1
        s='L' if (lc and not rc) else ('R' if (rc and not lc) else None)
        if s is not None and last is not None and s!=last: alt+=1
        if s is not None: last=s
        if i['h']<0.5 or i['tilt']>=60: break
    log.append(dict(ep=e,steps=k+1,surv=round((k+1)/30,2),vfwd_mean=round(float(np.mean(v)),3),vfwd_max=round(float(np.max(v)),3),tilt_mean=round(float(np.mean(tl)),1),tilt_end=round(float(tl[-1]),1),h_end=round(float(hh[-1]),3),alt=alt,lonly=lonly,ronly=ronly,x_end=round(float(xs[-1]-xs[0]),3)))
    print(log[-1], flush=True)
print('MEAN surv %.2f vfwd %.3f tilt %.1f'%(np.mean([x['surv'] for x in log]),np.mean([x['vfwd_mean'] for x in log]),np.mean([x['tilt_mean'] for x in log])))
json.dump(log,open(os.path.join(BC,'g1_ppo_eval_detail.json'),'w'),indent=1)
# what does the final policy output compared to stand? 
ob=env.reset()
with torch.no_grad(): a=actor(torch.as_tensor(ob[None],dtype=torch.float32)).numpy()[0]
print('init action |a| mean %.3f max %.3f'%(np.abs(a).mean(),np.abs(a).max()))
print('alpha',ck['alpha'],'ctrlrange semi',np.round(np.abs(env.m.actuator_ctrlrange[:,1])[:5],2))
