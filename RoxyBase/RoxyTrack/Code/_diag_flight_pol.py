import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, torch
from track_env import RoxyTrackEnv
from ppo_track2 import Policy
ck=torch.load(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\ppo_v13_ck800k.pt',weights_only=False)
pol=Policy(ck['obs_dim'],ck['act_dim'],ck['hidden']); pol.load_state_dict({k:v for k,v in ck['state_dict'].items() if k!='log_std'}); pol.eval()
env=RoxyTrackEnv(); npz=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\npz\LAFAN1\000065.npz'
env._cache.clear(); env.set_clip(npz); env.reset(frame=0); m=env.m; soles=set(env._sole)
def ncon_sole(d):
    c=0
    for i in range(d.ncon):
        con=d.contact[i]
        if con.geom1 in soles or con.geom2 in soles: c+=1
    return c
pcon=[]; pspd=[]; rspd=[]; ph=[]
for k in range(60):
    with torch.no_grad(): a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
    env.step(np.clip(a,env.lo,env.hi))
    t=min(env.frame,env.T-1)
    pcon.append(ncon_sole(env.d)); pspd.append(float(np.linalg.norm(env.d.qvel[0:3])))
    rspd.append(float(np.linalg.norm((env.Q[min(t+1,env.T-1)][0:3]-env.Q[max(t-1,0)][0:3])*15)))
    if env.d.qpos[1]<0.6 or t>=env.T-1: break
print("POLICY walk1: mean contacts %.2f/6, flight frames %.2f, speed mean %.2f m/s (ref %.2f)"%(
    np.mean(pcon), np.mean(np.array(pcon)==0), np.mean(pspd), np.mean(rspd)))
print("  ncon hist", np.bincount(np.array(pcon), minlength=7)[:7])
