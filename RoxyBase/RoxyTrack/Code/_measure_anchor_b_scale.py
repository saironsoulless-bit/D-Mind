import sys, json
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, torch
from track_env import RoxyTrackEnv
from eval_ramp import load_policy
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
q0=env.m.qpos0[env.qadr].copy(); lo=env.lo; hi=env.hi
STAND=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stand_clip.npz'
cands=json.load(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stable_candidates_v2.json'))['selected_clips']
bc,_=load_policy(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\bc_policy.pt')
def collect(pol, npz, n=30, starts=None):
    env._cache.clear(); env.set_clip(npz); T=env.T
    errs=[]; a2=[]
    for e in range(n):
        f0=0 if starts is None else int(starts[e % len(starts)])
        env.reset(frame=min(f0,T-2))
        for k in range(90):
            with torch.no_grad(): a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
            a_np=np.clip(a,env.lo,env.hi); errs.append((env.d.qpos[env.qadr]-q0)); a2.append(float(np.mean(a_np**2)))
            env.step(a_np)
            if env.d.qpos[1]<0.6: break
    E=np.abs(np.array(errs)); return E, np.mean(a2)
E_stand, a2_stand = collect(bc, STAND, 10)
E_walk, a2_walk = collect(bc, cands[0]['npz'], 10)
print("BC on STAND: mean|q-rest| %.3f rad, p90 %.3f, max %.3f, mean(a^2) %.3f | rms angle %.3f"%(
    E_stand.mean(), np.percentile(E_stand,90), E_stand.max(), a2_stand, np.sqrt((E_stand**2).mean())))
print("BC on WALK : mean|q-rest| %.3f rad, p90 %.3f, max %.3f, mean(a^2) %.3f | rms angle %.3f"%(
    E_walk.mean(), np.percentile(E_walk,90), E_walk.max(), a2_walk, np.sqrt((E_walk**2).mean())))
# normalized error definitions
print()
print("candidate normalizations (anchor penalty per step at weight w):")
for name,E in (('STAND',E_stand),('WALK',E_walk)):
    mse=(E**2).mean(); mae=E.mean(); norm=((E/np.maximum(np.abs(q0)+0.35,1e-6))**2).mean()
    print("  %-5s mean sq (rad^2) %.4f | mean abs %.4f | normalized sq %.4f | rms/0.35 %.4f"%(
        name,mse,mae,norm,mse/0.35**2))
