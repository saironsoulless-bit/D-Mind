import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, torch, csv
from track_env import RoxyTrackEnv
from ppo_track2 import Policy, torso_up_y, ET_IDX
ck=torch.load(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\ppo_ramp4.pt',weights_only=False)
pol=Policy(ck['obs_dim'],ck['act_dim'],ck['hidden']); pol.load_state_dict({k:v for k,v in ck['state_dict'].items() if k!='log_std'}); pol.eval()
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
rows=[x for x in csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\dataset_manifest.csv',encoding='utf-8')) if x['clip_id'].startswith('LAFAN1/walk1_subject1')]
env._cache.clear(); env.set_clip(rows[0]['npz']); T=env.T
rng=np.random.default_rng(11); sv=[]
for e in range(25):
    env.reset(frame=int(rng.integers(0,max(1,T-2))))
    for k in range(150):
        with torch.no_grad(): a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a,env.lo,env.hi))
        pos,quat,_,_=env.model_state(); rpos,_,_,_=env.ref_state(min(env.frame,env.T-1))
        if env.d.qpos[1]<0.6 or torso_up_y(quat)<0.8 or float(np.linalg.norm(pos-rpos,axis=1).mean())>0.8: break
    sv.append(k/30.0)
sv=np.array(sv); print("walk1 25 эп.: mean %.2f std %.2f min %.2f max %.2f"%(sv.mean(),sv.std(),sv.min(),sv.max()))
print("  >=1.5s: %d/25, >=4s: %d/25, <1s: %d/25"%( (sv>=1.5).sum(), (sv>=4).sum(), (sv<1).sum()))
print("  значения:",np.round(np.sort(sv),2))
