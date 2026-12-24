import sys, json
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, torch
from track_env import RoxyTrackEnv
from ppo_track2 import Policy, torso_up_y
from roxy_model import NAMES
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
m=env.m; fid=m.geom('floor').id
cands=json.load(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stable_candidates_v2.json'))['selected_clips']
ck=torch.load(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\ppo_walk_ck1200k.pt',weights_only=False)
pol=Policy(ck['obs_dim'],ck['act_dim'],ck['hidden']); pol.load_state_dict({k:v for k,v in ck['state_dict'].items() if k!='log_std'}); pol.eval()
def contacts(env):
    out=[]
    for i in range(env.d.ncon):
        c=env.d.contact[i]; g1=int(c.geom1); g2=int(c.geom2)
        n1=m.geom(g1).name; n2=m.geom(g2).name
        b1=m.body(int(m.geom_bodyid[g1])).name; b2=m.body(int(m.geom_bodyid[g2])).name
        out.append((n1,n2,b1,b2,float(c.dist)))
    return out
tot={}; floorpairs={}
for c in cands[:6]:
    env._cache.clear(); env.set_clip(c['npz']); T=env.T
    env.reset(frame=0); cp=[]
    for k in range(int(2.0*30)):
        with torch.no_grad(): a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a,env.lo,env.hi))
        for n1,n2,b1,b2,d in contacts(env):
            floor=(n1=='floor') or (n2=='floor')
            if floor:
                other=n2 if n1=='floor' else n1
                floorpairs[other]=floorpairs.get(other,0)+1
        cp.append(env.policy_ncon())
        if env.d.qpos[1]<0.6: break
    print("%-10s %-34s pol_ncon %.2f  frames %d"%(c['dataset'],c['clip_id'][-34:],np.mean(cp),len(cp)))
print("--- пары с ПОДОМ (floor) за все кадры политики: ---")
for k,v in sorted(floorpairs.items(),key=lambda kv:-kv[1]): print("  %-28s %d"%(k,v))
