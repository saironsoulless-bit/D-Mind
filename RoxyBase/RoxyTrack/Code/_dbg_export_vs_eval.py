import sys, json
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, torch
from track_env import RoxyTrackEnv
from eval_ramp import load_policy
cands=json.load(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stable_candidates_v2.json'))['selected_clips']
c=[x for x in cands if 'A339' in x['clip_id']][0]
def path(use_eval):
    env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
    p,_=load_policy(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\ppo_arep.pt')
    env._cache.clear(); env.set_clip(c['npz']); env.reset(frame=134)
    qs=[]
    for k in range(50):
        with torch.no_grad(): a=p(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a,env.lo,env.hi))
        qs.append(env.d.qpos.copy())
    return np.array(qs)
A=path(True); B=path(True)
print("determinism same path: max diff", np.abs(A-B).max())
# what differs: check reset state equality
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
env._cache.clear(); env.set_clip(c['npz']); env.reset(frame=134)
q_after_reset=env.d.qpos.copy()
print("after reset: h %.3f, qpos root %s"%(q_after_reset[1], np.round(q_after_reset[:3],3)))
p,_=load_policy(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\ppo_arep.pt')
with torch.no_grad(): a=p(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
print("action stats mean %.3f absmax %.3f"%(a.mean(),np.abs(a).max()))
env.step(np.clip(a,env.lo,env.hi)); print("after 1 step h %.3f"%env.d.qpos[1])
