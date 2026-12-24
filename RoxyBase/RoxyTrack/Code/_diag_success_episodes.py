import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, csv, torch
from track_env import RoxyTrackEnv
from ppo_track2 import Policy
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
rows=[x for x in csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\dataset_manifest.csv',encoding='utf-8')) if x['clip_id'].startswith('LAFAN1/walk1_subject1')]
env._cache.clear(); env.set_clip(rows[0]['npz']); T=env.T
ck=torch.load(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\ppo_ramp4.pt',weights_only=False)
pol=Policy(ck['obs_dim'],ck['act_dim'],ck['hidden']); pol.load_state_dict({k:v for k,v in ck['state_dict'].items() if k!='log_std'}); pol.eval()
rng=np.random.default_rng(11); res=[]
for e in range(50):
    f0=int(rng.integers(0,max(1,T-2))); env.reset(frame=f0)
    mg0=env.ref_margin(f0); nc0=env.ref_ncon(f0)
    for k in range(150):
        with torch.no_grad(): a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a,env.lo,env.hi))
        if env.d.qpos[1]<0.6: break
    res.append((f0, k/30.0, mg0, nc0))
res=np.array(res); ok=res[:,1]>=1.5
print("walk1 50 эп.: >=1.5с %d/50 (%.0f%%), mean surv %.2f"%(ok.sum(),100*ok.mean(),res[:,1].mean()))
print("  margin on success: mean %.3f  on fail: mean %.3f"%(res[ok,2].mean() if ok.any() else float('nan'), res[~ok,2].mean()))
print("  ncon_ref on success: mean %.2f  fail: %.2f"%(res[ok,3].mean(),res[~ok,3].mean()))
print("  frame0 on success:",np.sort(res[ok,0].astype(int))[:12], " fail median frame", np.median(res[~ok,0]))
print("  margin buckets: >0.05: %.2f s avg; 0..0.05: %.2f; <0: %.2f"%(
    res[res[:,2]>0.05,1].mean() if (res[:,2]>0.05).any() else -1,
    res[(res[:,2]>=0)&(res[:,2]<=0.05),1].mean() if ((res[:,2]>=0)&(res[:,2]<=0.05)).any() else -1,
    res[res[:,2]<0,1].mean()))
