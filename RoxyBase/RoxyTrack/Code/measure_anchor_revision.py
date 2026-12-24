import sys, json
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, torch
from track_env import RoxyTrackEnv
from eval_ramp import load_policy
from ppo_ramp import Roll
import reward_dm as RDM
STAND=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stand_clip.npz'
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
cands=json.load(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stable_candidates_v2.json'))['selected_clips']
W=dict(pose=0.65,anchor=0.02,contact=0.25,flight=0.20,root=0.15,vel=0.10,ee=0.15,com=0.10,cp=0.08)

def eval_stand_components(pol, n=10):
    env._cache.clear(); env.set_clip(STAND); T=env.T
    A2=[]; surv=[]; rew=[]; alive=[]; anchor=[]; pose=[]; tilt=[]
    for e in range(n):
        env.reset(frame=0); s=0
        for k in range(150):
            with torch.no_grad(): a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
            a_np=np.clip(a,env.lo,env.hi)
            A2.append(float(np.mean(a_np**2)))
            env.step(a_np); s=k+1
            if env.d.qpos[1]<0.6: break
        surv.append(s/30.0)
    return float(np.mean(surv)), float(np.mean(A2))

# zero-action baseline
def zero_pol(obs): return torch.zeros((1,48))
sz, az = eval_stand_components(zero_pol)
print("ZERO action on stand clip: surv %.2f s, mean(a^2) %.4f -> anchor=%.5f/step (%.0f%% of alive 0.08)"%(sz,az,0.02*az,100*0.02*az/0.08))
for name,path in (('BC+DAgger (init)',r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\bc_policy.pt'),
                  ('ppo_bcwalk@200k',r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\ppo_bcwalk.pt')):
    p,ck=load_policy(path)
    s,a2=eval_stand_components(p)
    print("%-18s stand surv %.2f s | mean(a^2) %.4f | anchor penalty/step %.5f (%.1f%% от alive 0.08)"%(name,s,a2,0.02*a2,100*0.02*a2/0.08))
# also candidate walking actions for reference: mean(a^2)
p,_=load_policy(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\bc_policy.pt')
env._cache.clear(); env.set_clip(cands[0]['npz']); env.reset(frame=50)
A2=[]
for k in range(40):
    with torch.no_grad(): a=p(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
    a_np=np.clip(a,env.lo,env.hi); A2.append(float(np.mean(a_np**2))); env.step(a_np)
print("BC on candidate walk clip: mean(a^2) %.4f -> anchor/step %.5f"%(np.mean(A2),0.02*np.mean(A2)))
# anchor weights needed to matter: w such that anchor penalty equals alive 0.08 (ACTIVE) or equals tilt/foot ~0.05*0.12..
for w in (0.02,0.1,0.3,1.0,2.0):
    print("  w_anchor=%.2f -> penalty/step on BC-stand actions %.4f (%.0f%% of alive 0.08)"%(w,w*az if az>0 else w*0.0,100*(w*az)/0.08 if az>0 else 0))
print("to make anchor penalty = alive 0.08 at BC-stand mean(a^2)=%.4f -> w_anchor = %.1f"%(az, 0.08/max(az,1e-9)))
