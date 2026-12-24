import sys, json
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, torch
from track_env import RoxyTrackEnv
from eval_ramp import load_policy
cands=json.load(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stable_candidates_v2.json'))['selected_clips']
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
p,ck=load_policy(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\ppo_walk_ck1400k.pt')
rng=np.random.default_rng(11)
rows=[]
for c in cands:
    env._cache.clear(); env.set_clip(c['npz']); T=env.T
    for e in range(25):
        f0=int(rng.integers(0,max(1,T-2))); env.reset(frame=f0)
        pos0=env.d.qpos[[0,2]].copy(); ref0=env.Q[f0][[0,2]].copy()
        for k in range(150):
            with torch.no_grad(): a=p(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
            env.step(np.clip(a,env.lo,env.hi))
            if env.d.qpos[1]<0.6: break
        n=k+1; rt=min(f0+n,T-1)
        pp=env.d.qpos[[0,2]]-pos0; rr=env.Q[rt][[0,2]]-ref0
        dx=float(np.linalg.norm(pp)); rdx=float(np.linalg.norm(rr))
        rows.append((c['clip_id'].split('/')[-1], n/30, dx, rdx, dx/(rdx+1e-9), c['clip_id']))
    if len(rows)>=50: break
rows=[x for x in rows if x[1]>=1.5]
dx=np.array([x[2] for x in rows]); rdx=np.array([x[3] for x in rows]); ratio=np.array([x[4] for x in rows])
print("эпизодов surv>=1.5с:",len(rows))
print("policy root_disp (m): mean %.3f median %.3f p90 %.3f"%(dx.mean(),np.median(dx),np.percentile(dx,90)))
print("ref root_disp (m): mean %.3f median %.3f p10 %.3f p90 %.3f"%(rdx.mean(),np.median(rdx),np.percentile(rdx,10),np.percentile(rdx,90)))
print("ratio dx/ref: median %.2f ; frac>=0.5: %.2f ; frac ratio>10: %.2f ; max %.1f"%(np.median(ratio), (ratio>=0.5).mean(), (ratio>10).mean(), ratio.max()))
print("ref_disp < 0.2 m: %d/%d ; < 0.05 m: %d"%( (rdx<0.2).sum(), len(rdx), (rdx<0.05).sum()))
print("of those prog>=0.5: how many have ref_disp<0.2m:", int(((ratio>=0.5)&(rdx<0.2)).sum()))
print("prog>=0.5 among ref_disp>=0.2m: %.2f (n=%d)"%((ratio[rdx>=0.2]>=0.5).mean(), (rdx>=0.2).sum()))
print("frozen frac (dx<5%%ref): %.2f"%((dx<0.05*rdx).mean()))
print("sample rows:", [(round(a,2),round(b,2),round(c,2),round(d,2)) for a,b,c,d in zip(dx,rdx,ratio,[x[1] for x in rows])][:12])
