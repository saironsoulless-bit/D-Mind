import sys, json
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, torch
from track_env import RoxyTrackEnv
from eval_ramp import load_policy
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
q_work=np.load(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\q_rest_work.npy'); hr=(env.hi-env.lo)/2.0
SW=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stand_work_clip.npz'
cands=json.load(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stable_candidates_v2.json'))['selected_clips']
bc,_=load_policy(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\bc_policy.pt')
class Z:
    def __call__(self,obs): return torch.zeros((1,48))
def dev(pol, npz, n=10, random_start=True):
    env._cache.clear(); env.set_clip(npz); T=env.T; sq=[]
    for e in range(n):
        env.reset(frame=0 if npz==SW else int(np.random.default_rng(e).integers(0,max(1,T-2))))
        for k in range(90):
            with torch.no_grad(): a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
            dq=(env.d.qpos[env.qadr]-q_work)/hr; sq.append(float(np.mean(dq**2)))
            env.step(np.clip(a,env.lo,env.hi))
            if env.d.qpos[1]<0.6: break
    return float(np.mean(sq))
print("dev from q_rest_work (mean((q-qwork)/half_range)^2 per step):")
for nm,pol in (('BC+DAgger',bc),('ZERO action (qpos0 T-pose)',Z())):
    print("  %-26s STAND_work %.4f | WALK(cand0) %.4f | WALK(cand5) %.4f"%(nm,dev(pol,SW),dev(pol,cands[0]['npz']),dev(pol,cands[5]['npz'])))
# reference actions deviation from q_work on walk
ws=[]
for c in cands[:6]:
    env._cache.clear(); env.set_clip(c['npz']); A=env.A
    ws.append(float(np.mean(((A-q_work)/hr)**2)))
print("REF walk A_ref dev from q_work: mean %.4f"%np.mean(ws))
