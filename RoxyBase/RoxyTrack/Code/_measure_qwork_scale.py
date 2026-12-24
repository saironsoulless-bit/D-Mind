import sys, json
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, torch
from track_env import RoxyTrackEnv
from eval_ramp import load_policy
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
q_work=np.load(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\q_rest_work.npy'); hr=(env.hi-env.lo)/2.0
SW=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stand_work_clip.npz'
# baseline PD hold (ctrl = q_work)
env._cache.clear(); env.set_clip(SW); env.reset(frame=0); s=0
for k in range(150):
    env.step(np.clip(q_work,env.lo,env.hi)); s+=1
    if env.d.qpos[1]<0.6: break
print("PD baseline: ctrl=q_rest_work hold %.2f s"% (s/30.0))
bc,_=load_policy(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\bc_policy.pt')
class Z:
    def __call__(self,obs): return torch.zeros((1,48))
def run(pol, n=30):
    env._cache.clear(); env.set_clip(SW); sv=[]; dev=[]; pose=[]; anchor=[]
    for e in range(n):
        env.reset(frame=0); seq=[]
        for k in range(150):
            with torch.no_grad(): a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
            dq=(env.d.qpos[env.qadr]-q_work)/hr; sq=float(np.mean(dq**2)); seq.append(sq)
            env.step(np.clip(a,env.lo,env.hi))
            if env.d.qpos[1]<0.6: break
        sv.append(len(seq)/30.0); dev.append(float(np.mean(seq)))
    return np.mean(sv), np.mean(dev)
for nm,pol in (('BC+DAgger',bc),('ZERO action',Z())):
    sv,dv=run(pol); print("%-11s stand_work surv %.2f s | mean((q-q_work)/hr)^2/step %.4f"%(nm,sv,dv))
# anchor penalty per step at weights
for w in (0.1,0.2,0.3,0.5,0.7,1.0):
    print("  w=%.1f -> on BC stand_work penalty %.4f/step"% (w, w*0.0))
