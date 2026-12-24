import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, torch
from track_env import RoxyTrackEnv
from balance_pretrain import BalanceRoll, eval_standing
from ppo_track2 import Policy
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
class Z:
    def __call__(self,obs): return torch.zeros((1,48))
def run(actor, n=10):
    roll=BalanceRoll(env, np.random.default_rng(3)); tot=[]; lens=[]
    for e in range(n):
        roll.start()
        for k in range(150):
            a=actor(torch.as_tensor(roll.obs[None],dtype=torch.float32)).detach().numpy()[0]
            obs,rew,term,trunc=roll.step(np.clip(a,env.lo,env.hi)); tot.append(rew); 
            if term or trunc: break
        lens.append(roll.steps)
    return float(np.mean(lens))/30.0, float(np.mean(tot))
ck=torch.load(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\bp.pt',weights_only=False)
pol=Policy(ck['obs_dim'],ck['act_dim'],ck['hidden']); pol.load_state_dict({k:v for k,v in ck['state_dict'].items() if k!='log_std'}); pol.eval()
print("zero-policy: surv %.2f s, mean reward %.3f"%run(Z()))
print("trained bp:  surv %.2f s, mean reward %.3f"%run(pol))
