import sys, json
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, torch
from track_env import RoxyTrackEnv
from eval_ramp import load_policy
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
q0=env.m.qpos0[env.qadr].copy(); hr=(env.hi-env.lo)/2.0
STAND=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stand_clip.npz'
cands=json.load(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stable_candidates_v2.json'))['selected_clips']
env._cache.clear(); env.set_clip(STAND); q_rest_work=env.Q[0][env.qadr].copy()
print("work-stand (stand_clip f0) vs bind-rest qpos0: mean|d| %.3f rad, max %.2f"%(np.abs(q_rest_work-q0).mean(),np.abs(q_rest_work-q0).max()))
bc,_=load_policy(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\bc_policy.pt')
def dev(npz, n=8):
    env._cache.clear(); env.set_clip(npz); T=env.T; E=[]
    for e in range(n):
        env.reset(frame=0 if npz==STAND else int(np.random.default_rng(e).integers(0,max(1,T-2))))
        for k in range(90):
            with torch.no_grad(): a=bc(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
            E.append(env.d.qpos[env.qadr]-q_rest_work); env.step(np.clip(a,env.lo,env.hi))
            if env.d.qpos[1]<0.6: break
    return np.array(E)
Es=dev(STAND); Ew=dev(cands[0]['npz'])
for nm,E in (('STAND',Es),('WALK',Ew)):
    print("BC %-5s vs work-stand: mean|d| %.3f rms %.3f | mean sq (sig=.35) %.3f | mean sq /halfrange %.3f"%(
        nm,np.abs(E).mean(),np.sqrt((E**2).mean()),((E/0.35)**2).mean(),((E/hr)**2).mean()))
# ref walk deviation from working-stand pose
env._cache.clear(); env.set_clip(cands[0]['npz']); Qw=env.Q[:, env.qadr]
print("REF walk vs work-stand: mean|d| %.3f rms %.3f | sq sig=.35 %.3f"%(
    np.abs(Qw-q_rest_work).mean(),np.sqrt(((Qw-q_rest_work)**2).mean()),(((Qw-q_rest_work)/0.35)**2).mean()))
