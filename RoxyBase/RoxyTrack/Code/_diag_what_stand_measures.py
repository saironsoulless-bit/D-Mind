import sys, json
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, torch
from track_env import RoxyTrackEnv
from eval_ramp import load_policy, _foot_contacts
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
STAND=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stand_clip.npz'
class Z:
    def __call__(self,obs): return torch.zeros((1,48))
def run(pol, ctrl_mode, n=200):
    env._cache.clear(); env.set_clip(STAND); sv=[]; mp=[]; still=[]
    for e in range(n):
        env.reset(frame=0); m=[]
        for k in range(150):
            if ctrl_mode=='zero': a=np.zeros(48)
            elif ctrl_mode=='q0': a=env.m.qpos0[env.qadr]
            else:
                with torch.no_grad(): a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
            env.step(np.clip(a,env.lo,env.hi)); m.append(float(env.d.qpos[1]))
            if env.d.qpos[1]<0.6: break
        sv.append(len(m)/30.0); still.append(min(m)>0.85)
    return np.mean(sv), np.std(sv), float(np.mean(still))
print("STAND-clip (== walk1 f0) под разными ctrl:")
for nm,mode in (('zero action (ctrl->qpos0=T-pose)','zero'),('ctrl=qpos0 (T-pose)','q0')):
    a,b,c=run(None,mode); print("  %-38s surv %.2f±%.2f  height>0.85 all-time %.2f"%(nm,a,b,c))
for name,path in (('BC+DAgger',r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\bc_policy.pt'),('ppo_arep@200k',r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\ppo_arep_ck200k.pt')):
    p,_=load_policy(path); a,b,c=run(p,'pol'); print("  %-38s surv %.2f±%.2f  height>0.85 all-time %.2f"%(name,a,b,c))
