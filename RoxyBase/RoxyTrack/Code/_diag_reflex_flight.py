import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, torch
from track_env import RoxyTrackEnv
from ppo_track2 import Policy
NPZ=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\npz\LAFAN1\000065.npz'
def load(p):
    ck=torch.load(p,weights_only=False); pol=Policy(ck['obs_dim'],ck['act_dim'],ck['hidden'])
    pol.load_state_dict({k:v for k,v in ck['state_dict'].items() if k!='log_std'}); pol.eval(); return pol
env=RoxyTrackEnv()
print("sole capsules:", [env.m.geom(g).name for g in env._sole])
def run(pol, reflex, scale=0.3, n=25):
    fl=[]; pn=[]; rn=[]; surv=[]
    rng=np.random.default_rng(3)
    for e in range(n):
        env._cache.clear(); env.set_clip(NPZ)
        r=env.ensure_reflex(reflex, reflex)
        if reflex: r.spring*=scale; r.damper*=scale; r.vest_k*=scale
        env.reset(frame=int(rng.integers(0,max(2,env.T-2))))
        cp=[]; cr=[]
        for k in range(90):
            with torch.no_grad(): a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
            env.step(np.clip(a,env.lo,env.hi))
            cp.append(env.policy_ncon()); cr.append(env.ref_ncon(min(env.frame,env.T-1)))
            if env.d.qpos[1]<0.6: break
        fl.append(np.mean((np.array(cp)==0)&(np.array(cr)>0))); pn.append(np.mean(cp)); rn.append(np.mean(cr)); surv.append(len(cp)/30)
    return np.mean(fl)*100, np.mean(pn), np.mean(rn), np.mean(surv), np.std(surv)
print("ckpt | reflex | flight% | ncon_pol | ncon_ref | surv(s)")
for name,p in (("2.4M no-reflex ckpt",r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\ppo_v13.pt'),("reflex-run ckpt 2.8M",r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\ppo_ref.pt')):
    pol=load(p)
    for rf in (False,True):
        f,pn,rn,s,ss=run(pol,rf)
        print("%-22s | %-6s | %5.1f%% | %.2f | %.2f | %.2f±%.2f"%(name,rf,f,pn,rn,s,ss))
