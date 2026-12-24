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
    for e in range(50):
        f0=int(rng.integers(0,max(1,T-2))); env.reset(frame=f0)
        pos0=env.d.qpos[[0,2]].copy(); ref0=env.Q[f0][[0,2]].copy()
        for k in range(150):
            with torch.no_grad(): a=p(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
            env.step(np.clip(a,env.lo,env.hi))
            if env.d.qpos[1]<0.6: break
        n=k+1; rt=min(f0+n,T-1)
        dx=float(np.linalg.norm(env.d.qpos[[0,2]]-pos0)); rdx=float(np.linalg.norm(env.Q[rt][[0,2]]-ref0))
        rows.append(dict(ds=c['dataset'],surv=n/30,dx=dx,rdx=rdx,ratio=dx/(rdx+1e-9),n=n,clip=c['clip_id']))
L=[x for x in rows if x['surv']>=1.5]
print("ALL %d, long(surv>=1.5s) %d"%(len(rows),len(L)))
rdx=np.array([x['rdx'] for x in L]); ratio=np.array([x['ratio'] for x in L]); dx=np.array([x['dx'] for x in L])
print("long: ref_disp median %.2f  p10 %.2f  frac<0.2m %.2f  frac<0.05m %.2f"%(np.median(rdx),np.percentile(rdx,10),(rdx<0.2).mean(),(rdx<0.05).mean()))
print("long: ratio dx/ref median %.2f mean %.2f p90 %.2f max %.1f  frac>=0.5 %.2f"%(np.median(ratio),ratio.mean(),np.percentile(ratio,90),ratio.max(),(ratio>=0.5).mean()))
print("long: dx median %.2f ; frac frozen(dx<5%%rdx) %.2f"%((np.median(dx)),(dx<0.05*rdx).mean()))
tiny=[x for x in L if x['rdx']<0.2]
print("long & ref_disp<0.2m: %d; их ratio median %.1f max %.1f"%(len(tiny),np.median([x['ratio'] for x in tiny]) if tiny else -1,max([x['ratio'] for x in tiny]) if tiny else -1))
print("long & ref_disp>=0.2m: %d frac ratio>=0.5 %.2f"%((rdx>=0.2).sum(),(ratio[rdx>=0.2]>=0.5).mean() if (rdx>=0.2).any() else -1))
print("short episodes (<1.5s): %d ; ref_disp median %.3f"%(len(rows)-len(L),np.median([x['rdx'] for x in rows if x['surv']<1.5])))
print("long ratio>10 count:",int((ratio>10).sum()), " их ref_disp:", [round(x['rdx'],3) for x in L if x['ratio']>10][:10])
# по датасетам
for ds in ('BandaiNamco','SomaUniform','CMU_MoCap'):
    Ld=[x for x in L if x['ds']==ds]
    if Ld: print("  %-11s n=%3d med ratio %.2f  frac frozen %.2f"%(ds,len(Ld),np.median([x['ratio'] for x in Ld]),(np.array([x['dx'] for x in Ld])<0.05*np.array([x['rdx'] for x in Ld])).mean()))
