import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, torch
from track_env import RoxyTrackEnv
from ppo_track2 import Policy
env=RoxyTrackEnv(); env.set_clip(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\npz\LAFAN1\000065.npz'); env.reset(frame=0)
ck=torch.load(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\ppo_c2.pt',weights_only=False)
pol=Policy(ck['obs_dim'],ck['act_dim'],ck['hidden']); pol.load_state_dict({k:v for k,v in ck['state_dict'].items() if k!='log_std'}); pol.eval()
hmin_fl=[]; hmin_c=[]; realf=[]
for k in range(90):
    with torch.no_grad(): a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
    env.step(np.clip(a,env.lo,env.hi))
    nh=env.sole_min_height(); t=min(env.frame,env.T-1)
    if env.policy_ncon()==0 and env.ref_ncon(t)>0: hmin_fl.append(nh)
    else: hmin_c.append(nh)
hmin_fl=np.array(hmin_fl)
print("flight frames %d/%d; min sole height in flight: mean %.3f m, min %.3f, frac>0.02m %.2f"%(len(hmin_fl),len(hmin_fl)+len(hmin_c),hmin_fl.mean() if len(hmin_fl) else -1,hmin_fl.min() if len(hmin_fl) else -1,(hmin_fl>0.02).mean() if len(hmin_fl) else -1))
print("contact frames min height mean %.3f"%np.mean(hmin_c))
