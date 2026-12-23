import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, torch, csv
from track_env import RoxyTrackEnv, bad_clip_ids
from ppo_track2 import Policy, torso_up_y, ET_IDX, ET_LINK, ET_TILT, ET_H
from eval_v2 import CLIPS
ck=torch.load(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\ppo_c2.pt',weights_only=False)
pol=Policy(ck['obs_dim'],ck['act_dim'],ck['hidden']); pol.load_state_dict({k:v for k,v in ck['state_dict'].items() if k!='log_std'}); pol.eval()
env=RoxyTrackEnv(); env.ensure_reflex(True, True)
r=env._reflex; r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
bad=bad_clip_ids()
rows=[x for x in csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\dataset_manifest.csv',encoding='utf-8')) if x['dataset']!='100STYLE' and x['clip_id'] not in bad]
print("ckpt step", ck.get('global_step'))
print("%-14s %7s %6s %7s %9s %9s %9s"%("clip","flight%","ncon","ncref","surv","mpjpe","ref_fl%"))
for pref in CLIPS:
    cand=[x for x in rows if x['clip_id'].startswith(pref)][0]; npz=cand['npz']
    rng=np.random.default_rng(7); fl=[]; pn=[]; rn=[]; sv=[]; mp=[]; rfl=[]
    env._cache.clear(); env.set_clip(npz); T=env.T
    for e in range(25):
        f0=int(rng.integers(0,max(1,T-2))); env.reset(frame=f0)
        cp=[]; cr=[]; m=[]
        for k in range(150):
            with torch.no_grad(): a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
            env.step(np.clip(a,env.lo,env.hi))
            t=min(env.frame,env.T-1); cp.append(env.policy_ncon()); cr.append(env.ref_ncon(t))
            pos,quat,_,_=env.model_state(); rpos,_,_,_=env.ref_state(t)
            m.append(float(np.linalg.norm(pos-rpos,axis=1).mean()))
            d=float(np.linalg.norm(pos-rpos,axis=1)[ET_IDX].mean())
            if env.d.qpos[1]<ET_H or m[-1]>0.8 or d>ET_LINK or torso_up_y(quat)<ET_TILT: break
        cp=np.array(cp); cr=np.array(cr)
        fl.append(np.mean((cp==0)&(cr>0))); pn.append(cp.mean()); rn.append(cr.mean()); sv.append(len(cp)/30); mp.append(np.mean(m)); rfl.append(np.mean(cr==0))
    print("%-14s %6.1f%% %6.2f %7.2f %7.2f±%.2f %8.3f %8.1f%%"%(pref.split('/')[-1][:14],100*np.mean(fl),np.mean(pn),np.mean(rn),np.mean(sv),np.std(sv),np.mean(mp),100*np.mean(rfl)))
