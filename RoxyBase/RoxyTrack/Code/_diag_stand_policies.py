import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, torch
from track_env import RoxyTrackEnv
from ppo_track2 import Policy as P2
from bc_train_fast import Policy as PB
env=RoxyTrackEnv(); STAND=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stand_clip.npz'
def surv(act_fn, n=10):
    out=[]
    for i in range(n):
        env._cache.clear(); env.set_clip(STAND); env.reset(frame=0)
        for k in range(150):
            env.step(np.clip(act_fn(env),env.lo,env.hi))
            if env.d.qpos[1]<0.6: break
        out.append(k/30.0)
    return np.mean(out), np.std(out)
print("zero action (ctrl=0 -> rest):", surv(lambda e: np.zeros(48)))
ck=torch.load(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\bc_policy.pt',weights_only=False)
p=PB(ck['obs_dim'],ck['act_dim'],ck['hidden']); p.load_state_dict(ck['state_dict']); p.eval()
print("BC policy on stand clip:", surv(lambda e: p(torch.as_tensor(e.obs()[None],dtype=torch.float32)).detach().numpy()[0]))
ck2=torch.load(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\balance_only.pt',weights_only=False)
p2=P2(ck2['obs_dim'],ck2['act_dim'],ck2['hidden']); p2.load_state_dict({k:v for k,v in ck2['state_dict'].items() if k!='log_std'}); p2.eval()
print("balance_only(400k) on stand clip:", surv(lambda e: p2(torch.as_tensor(e.obs()[None],dtype=torch.float32)).detach().numpy()[0]))
