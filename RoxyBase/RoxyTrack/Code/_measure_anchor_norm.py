import sys, json
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, torch
from track_env import RoxyTrackEnv
from eval_ramp import load_policy
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
q0=env.m.qpos0[env.qadr].copy(); hr=(env.hi-env.lo)/2.0
STAND=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stand_clip.npz'
cands=json.load(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stable_candidates_v2.json'))['selected_clips']
bc,_=load_policy(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\bc_policy.pt')
def collect(npz, n=10):
    env._cache.clear(); env.set_clip(npz); T=env.T; E=[]
    for e in range(n):
        env.reset(frame=0 if npz==STAND else int(np.random.default_rng(e).integers(0,max(1,T-2))))
        for k in range(90):
            with torch.no_grad(): a=bc(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
            E.append(env.d.qpos[env.qadr]-q0); env.step(np.clip(a,env.lo,env.hi))
            if env.d.qpos[1]<0.6: break
    return np.array(E)
Es=collect(STAND); Ew=collect(cands[0]['npz'])
print("half-range stats: median %.2f rad, p10 %.2f, p90 %.2f, max %.2f"%(np.median(hr),np.percentile(hr,10),np.percentile(hr,90),hr.max()))
for name,E in (('STAND',Es),('WALK',Ew)):
    print("%-5s abs mean %.3f | A (q-q0)/0.35 sq %.3f | B /halfrange sq %.3f | C mean|q-q0|/hr %.3f"%(
        name,np.abs(E).mean(),((E/0.35)**2).mean(),((E/hr)**2).mean(),(np.abs(E)/hr).mean()))
