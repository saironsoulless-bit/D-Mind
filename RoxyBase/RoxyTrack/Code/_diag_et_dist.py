import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, csv, torch
from track_env import RoxyTrackEnv, bad_clip_ids
from ppo_track2 import torso_up_y, ET_IDX
from bc_train_fast import Policy
V4=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4'
ck=torch.load(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\bc_policy.pt',weights_only=False)
pol=Policy(ck['obs_dim'],ck['act_dim'],ck['hidden']); pol.load_state_dict(ck['state_dict']); pol.eval()
env=RoxyTrackEnv(); bad=bad_clip_ids()
rows=[r for r in csv.DictReader(open(V4+r'\dataset_manifest.csv',encoding='utf-8')) if r['dataset']!='100STYLE' and r['split']=='train' and r['clip_id'] not in bad]
rng=np.random.default_rng(0); ups=[]; hs=[]; links=[]; mps=[]; kinds={}
for ep in range(60):
    r=rows[int(rng.integers(0,len(rows)))]; env._cache.clear(); env.set_clip(r['npz']); env.reset(frame=int(rng.integers(0,max(1,env.T-2))))
    for k in range(150):
        with torch.no_grad(): a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a,env.lo,env.hi))
        t=min(env.frame,env.T-1); pos,quat,tilt,fy=env.model_state(); rpos,rq,rt,rf=env.ref_state(t)
        up=float(torso_up_y(quat)); h=float(env.d.qpos[1]); d=float(np.linalg.norm(pos-rpos,axis=1)[ET_IDX].mean()); mp=float(np.linalg.norm(pos-rpos,axis=1).mean())
        if up<0.8 or h<0.6 or d>0.5 or mp>0.8:
            ups.append(up); hs.append(h); links.append(d); mps.append(mp)
            kinds['tilt' if up<0.8 else ('h' if h<0.6 else ('link' if d>0.5 else 'mp'))]=kinds.get('tilt' if up<0.8 else ('h' if h<0.6 else ('link' if d>0.5 else 'mp')),0)+1
            break
ups=np.array(ups); hs=np.array(hs); links=np.array(links); mps=np.array(mps)
print("ET точек:",len(ups)," kinds:",kinds)
print("  up_y at ET: min %.3f mean %.3f max %.3f  (tilt deg: %.1f..%.1f)"%(ups.min(),ups.mean(),ups.max(),np.degrees(np.arccos(np.clip(ups,0,1))).min(),np.degrees(np.arccos(np.clip(ups,0,1))).max()))
print("  h at ET: min %.3f mean %.3f max %.3f"%(hs.min(),hs.mean(),hs.max()))
print("  link at ET: mean %.3f  mpjpe at ET: mean %.3f"%(links.mean(),mps.mean()))
print("  frac h>0.55: %.2f ; frac up<0.7: %.2f"%( (hs>0.55).mean(), (ups<0.7).mean()))
