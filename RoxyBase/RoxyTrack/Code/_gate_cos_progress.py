import sys, json, os, numpy as np, torch
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from eval_ramp import load_policy, run_episode
ROOT=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'; BC=os.path.join(ROOT,'Data','bc')
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
qw=np.load(os.path.join(BC,'q_rest_work.npy')).astype(np.float32)
bc,_=load_policy(os.path.join(BC,'bc_policy.pt'))
cands=json.load(open(os.path.join(BC,'stable_candidates_v2.json'),encoding='utf-8'))['selected_clips']
class Gate:
    def __init__(self,pol,thr,shape): self.pol=pol; self.thr=thr; self.shape=shape
    def __call__(self,x):
        with torch.no_grad():
            o=x.numpy()[0]; v=o[209:212]; sp=float(np.linalg.norm(v[[0,2]])); g=float(np.clip(sp/self.thr,0,1))
            if self.shape=='smooth': g=g*g*(3-2*g)
            return g*self.pol(x)+(1.0-g)*torch.as_tensor(qw)[None]
pol=Gate(bc,0.40,'smooth')
# cos over episodes (progress direction)
rng=np.random.default_rng(11); rcs=[]; surv=[]; prog=[]
for c in cands:
    env._cache.clear(); env.set_clip(c['npz']); T=env.T
    for e in range(50):
        f0=int(rng.integers(0,max(1,T-2))); env.reset(frame=f0)
        p0=env.d.qpos[[0,2]].copy(); r0=env.Q[f0][[0,2]].copy(); n=0
        for k in range(150):
            with torch.no_grad(): a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
            env.step(np.clip(a,env.lo,env.hi)); n+=1; t=min(env.frame,T-1)
            if float(env.d.qpos[1])<0.6: break
        pv=env.d.qpos[[0,2]]-p0; rv=env.Q[t][[0,2]]-r0
        if np.linalg.norm(pv)>0.05 and np.linalg.norm(rv)>0.05: rcs.append(float(pv@rv/(np.linalg.norm(pv)*np.linalg.norm(rv)+1e-9)))
        surv.append(n/30.0)
        if np.linalg.norm(rv)>0.2: prog.append(float(np.linalg.norm(pv)/np.linalg.norm(rv)))
print('smooth40: n_ep %d | cos mean %.3f median %.3f (n=%d) | surv mean %.2f s | progress ratio mean %.2f median %.2f (n=%d)'%(
  len(surv),np.mean(rcs),np.median(rcs),len(rcs),np.mean(surv),np.mean(prog),np.median(prog),len(prog)))
# walk_ok by displacement with full eval is in gate_best_eval.json: print displacement stats
d=json.load(open(os.path.join(BC,'gate_best_eval.json')))['smooth40']['walk']
cls=json.load(open(os.path.join(BC,'candidates_v3_classified.json'),encoding='utf-8'))
disp={c['clip_id'] for c in cls['clips'] if c['class_win']=='displacement'}
pcs=[pc for pc in d['per_clip'] if pc['clip'] in disp]; n=sum(pc['n_ep'] for pc in pcs); ok=sum(pc['walk_ok'] for pc in pcs); gait=sum(pc.get('gait_cycle_all',0) for pc in pcs)
print('DISP smooth40: n=%d walking %.3f gait %.3f surv %.2f mpjpe %.3f flight %.3f frozen %d'%(n,ok/n,gait/n,sum(pc['surv_mean']*pc['n_ep'] for pc in pcs)/n,sum(pc['mpjpe']*pc['n_ep'] for pc in pcs)/n,sum(pc['flight']*pc['n_ep'] for pc in pcs)/n,sum(pc['frozen'] for pc in pcs)))
