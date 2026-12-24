import sys, json
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, torch
from track_env import RoxyTrackEnv
from eval_ramp import load_policy
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
q0=env.m.qpos0[env.qadr].copy(); hr=(env.hi-env.lo)/2.0
STAND=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stand_clip.npz'
cands=json.load(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stable_candidates_v2.json'))['selected_clips']
env._cache.clear(); env.set_clip(STAND); q_ws=env.Q[0][env.qadr].copy()
print("qpos0 (rest/bind) vs work-stand: mean|d| %.3f, max %.3f"%(np.abs(q_ws-q0).mean(),np.abs(q_ws-q0).max()))
bc,_=load_policy(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\bc_policy.pt')
def dev(npz, n=10):
    env._cache.clear(); env.set_clip(npz); T=env.T; E0=[]; EW=[]; A2=[]
    for e in range(n):
        env.reset(frame=0 if npz==STAND else int(np.random.default_rng(e).integers(0,max(1,T-2))))
        for k in range(90):
            with torch.no_grad(): a=bc(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
            a_np=np.clip(a,env.lo,env.hi); A2.append(np.mean(a_np**2))
            E0.append(env.d.qpos[env.qadr]-q0); EW.append(env.d.qpos[env.qadr]-q_ws)
            env.step(a_np)
            if env.d.qpos[1]<0.6: break
    return np.array(E0),np.array(EW),float(np.mean(A2))
for nm,npz in (('STAND',STAND),('WALK',cands[0]['npz'])):
    E0,EW,a2=dev(npz)
    print("%-5s n=%d | vs qpos0: mean|d| %.3f rms %.3f sq(sig.35) %.3f sq/halfrange %.3f | vs workstance: mean %.3f sq(sig.35) %.3f | mean a^2 %.3f"%(
        nm,len(E0),np.abs(E0).mean(),np.sqrt((E0**2).mean()),((E0/0.35)**2).mean(),((E0/hr)**2).mean(),
        np.abs(EW).mean(),((EW/0.35)**2).mean(),a2))
# reference walk vs qpos0 and vs workstance
env._cache.clear(); env.set_clip(cands[0]['npz']); Qw=env.Q[:, env.qadr]
print("REF walk vs qpos0: mean %.3f sq(sig.35) %.3f | vs workstance: mean %.3f sq(sig.35) %.3f"%(
    np.abs(Qw-q0).mean(),((Qw-q0)/0.35).__pow__(2).mean(),np.abs(Qw-q_ws).mean(),((Qw-q_ws)/0.35).__pow__(2).mean()))
