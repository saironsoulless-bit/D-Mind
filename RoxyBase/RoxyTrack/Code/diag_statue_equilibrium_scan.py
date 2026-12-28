import sys, os, json
HERE=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,HERE)
import roxy_model
roxy_model.POS_XML=os.path.join(HERE,'roxy_track_v3_g1gain_sole.xml')
import numpy as np, torch
from track_env import RoxyTrackEnv
from eval_vel import load_pol
BC=os.path.join(os.path.dirname(HERE),'Data','bc')
CLIP=os.path.join(BC,'stand_work_clip_15s.npz')
def pitch(env):
    h=env.d.xpos[env._bids[0]]; c=env.d.xpos[env._bids[2]]; v=c-h
    return float(np.degrees(np.arctan2(v[2],v[1])))
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
env._ensure_ref()
names=['gate_policy_ck25k.pt','distill_policy_ck25k.pt','distill_policy_ck50k.pt','distill_policy_ck75k.pt','ppo_idle_ck100k.pt','zero_work_baked.pt','balance_work_baked.pt']
out={}
for nm in names:
    pol,ck=load_pol(os.path.join(BC,nm))
    env._cache.clear(); env.set_clip(CLIP); env.reset(frame=0)
    ok=True
    for k in range(450):
        with torch.no_grad(): a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a,env.lo,env.hi))
        if env.d.qpos[1]<0.6: ok=False; break
    if not ok:
        print(nm,'fell'); continue
    q=env.d.qpos.copy(); v=env.d.qvel.copy()
    env.reset(frame=0); env.d.qpos[:]=q; env.d.qvel[:]=v; env.mj.mj_forward(env.m,env.d)
    ps=[]
    for k in range(150):
        with torch.no_grad(): a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a,env.lo,env.hi)); ps.append(pitch(env))
    ps=np.array(ps); out[nm]=dict(rng=float(np.ptp(ps)), std=float(ps.std()))
    print('%-24s rng %.5f std %.6f'%(nm,np.ptp(ps),ps.std()), flush=True)
    json.dump(out, open(os.path.join(BC,'diag_statue_equilibrium_scan.json'),'w'), indent=1)
