import sys, numpy as np, torch, json
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from eval_ramp import load_policy
from eval_idle import IDLE_NPZ
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
pol,_=load_policy(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\distill_policy.pt')
qw=np.load(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\q_rest_work.npy')
env._cache.clear(); env.set_clip(IDLE_NPZ); T=env.T
rng=np.random.default_rng(7)
def ep(ctrl,f0):
    env.reset(frame=f0); mp=[]; hs=[]
    for k in range(T-f0-1):
        with torch.no_grad(): a=ctrl(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0] if ctrl is not None else qw.copy()
        env.step(np.clip(a,env.lo,env.hi)); t=min(env.frame,T-1) if False else min(env.frame,T-1)
        p,qq,_,_=env.model_state(); rp,_,_,_=env.ref_state(t)
        mp.append(float(np.linalg.norm(p-rp,axis=1).mean())); hs.append(float(env.d.qpos[1]))
        if env.d.qpos[1]<0.6: break
    return len(mp)/30.0, float(np.mean(mp)), mp, hs
# test a set of starts covering the loop
bad_s=[]; bad_z=[]; both=0
for f0 in range(0,T-1,15):
    s=ep(pol,f0); z=ep(None,f0)
    if s[0]<T-f0-1-15: bad_s.append((f0,round(s[0],2),round(z[0],2),round(s[1],3)))
    if z[0]<T-f0-1-15: bad_z.append(f0)
print('starts where student falls:',bad_s[:20],'count',len(bad_s))
print('starts where zero-teacher falls (count):',len(bad_z))
# what does the student do at a failing start? compare its action to q_work
if bad_s:
    f0=bad_s[0][0]; env.reset(frame=f0)
    with torch.no_grad(): a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
    print('failing start',f0,'| student action mean %.3f vs q_work mean %.3f | mean|a-qw| %.4f | max|a-qw| %.3f'%(a.mean(),qw.mean(),np.abs(a-qw).mean(),np.abs(a-qw).max()))
    print('  top diffs:', [(i,round(float(x),3)) for i,x in enumerate(a-qw) if abs(x)>0.05][:10])
