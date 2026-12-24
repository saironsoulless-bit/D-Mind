import sys, json, numpy as np, torch
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from eval_ramp import load_policy
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
pol,ck=load_policy(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\balance_work_baked.pt')
cands=json.load(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stable_candidates_v2.json'))['selected_clips']
c=[x for x in cands if 'dataset-1_walk_sad_002' in x['clip_id']][0]
env._cache.clear(); env.set_clip(c['npz']); env.reset(frame=65)
print("episode sad_002 f65: step, h, tilt, ncon, ncon_ref, root_dx, mpjpe")
p0=env.d.qpos[[0,2]].copy()
for k in range(80):
    with torch.no_grad(): a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
    env.step(np.clip(a,env.lo,env.hi)); t=min(env.frame,env.T-1)
    pos,q,tl,fy=env.model_state(); rp,_,_,_=env.ref_state(t)
    if k%6==0 or env.d.qpos[1]<0.6:
        print("  k%3d h %.3f tilt %.1f ncon %d/%d dx %+.3f mpjpe %.3f | a mean %.3f max %.2f"%(k,env.d.qpos[1],tl,env.policy_ncon(),env.ref_ncon(t),float(env.d.qpos[0]-p0[0]),float(np.linalg.norm(pos-rp,axis=1).mean()),float(np.mean(a)),float(np.abs(a).max())))
    if env.d.qpos[1]<0.6: break
