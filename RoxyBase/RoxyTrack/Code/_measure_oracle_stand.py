import sys, json
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, torch
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
q0=env.m.qpos0[env.qadr].copy(); hr=(env.hi-env.lo)/2.0
STAND=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stand_clip.npz'
env._cache.clear(); env.set_clip(STAND); q_ws=env.Q[0][env.qadr].copy()
# oracle stand in work-stand pose: ctrl = q_ws (PD holds work stance)
env.reset(frame=0); surv=0; rs=[]; asym=[]; alt=[]
for k in range(150):
    env.step(np.clip(q_ws,env.lo,env.hi)); surv=k+1
    if env.d.qpos[1]<0.6: break
print("ORACLE stand (ctrl=q_workstand): surv %.2f s, height %.3f"%(surv/30.0, env.d.qpos[1]))
# oracle walking: reference actions A_ref on a displacement clip
cands=json.load(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stable_candidates_v2.json'))['selected_clips']
env._cache.clear(); env.set_clip(cands[0]['npz']); env.reset(frame=60)
d=np.abs(env.A[60]-q_ws); print("REF walk A_ref vs workstand: mean|d| %.3f, rms %.3f, mean sq sigma.35 %.3f, mean sq/hr %.3f"%(
    d.mean(),np.sqrt((d**2).mean()),((d/0.35)**2).mean(),((d/hr)**2).mean()))
d0=np.abs(env.A[60]-q0); print("REF walk A_ref vs qpos0: mean|d| %.3f, sq/hr %.3f"%(d0.mean(),((d0/hr)**2).mean()))
