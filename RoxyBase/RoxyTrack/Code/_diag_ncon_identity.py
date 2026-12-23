import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, torch
from track_env import RoxyTrackEnv
from ppo_track2 import Policy
env=RoxyTrackEnv(); env.set_clip(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\npz\LAFAN1\000065.npz'); env.reset(frame=0)
soles=set(env._sole); m=env.m
ck=torch.load(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\ppo_c2.pt',weights_only=False)
pol=Policy(ck['obs_dim'],ck['act_dim'],ck['hidden']); pol.load_state_dict({k:v for k,v in ck['state_dict'].items() if k!='log_std'}); pol.eval()
diff=0; tot=0
for k in range(60):
    with torch.no_grad(): a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
    env.step(np.clip(a,env.lo,env.hi))
    dc=env.d.contact
    sole_floor=0; other=0
    for i in range(len(dc)):
        g1,g2=dc[i].geom1,dc[i].geom2
        nm1,nm2=m.geom(g1).name,m.geom(g2).name
        if (g1 in soles and nm2=='floor') or (g2 in soles and nm1=='floor'): sole_floor+=1
        elif g1 in soles or g2 in soles: other+=1
    ph=env.policy_ncon()
    tot+=1
    if ph!=sole_floor: diff+=1
    if k<5: print("k%d: policy_ncon=%d, actual sole-floor contacts=%d, sole-other=%d"%(k,ph,sole_floor,other))
print("mismatch (height-proxy vs real sole-floor contact): %d/%d"%(diff,tot))
