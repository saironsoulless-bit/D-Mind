import sys, json
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(); q0=env.m.qpos0[env.qadr].copy()
STAND=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stand_clip.npz'
cands=json.load(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stable_candidates_v2.json'))['selected_clips']
env._cache.clear(); env.set_clip(STAND); Qs=env.Q[:, env.qadr]
Ds=np.abs(Qs-q0)
print("REF stand clip dev from rest: mean|q-q0| %.3f rad rms %.3f | at frame0 %.3f"%(Ds.mean(),np.sqrt((Ds**2).mean()),np.abs(Qs[0]-q0).mean()))
env._cache.clear(); env.set_clip(cands[0]['npz']); Qw=env.Q[:, env.qadr]
Dw=np.abs(Qw-q0)
print("REF walk clip (cand0) dev from rest: mean %.3f rms %.3f"%(Dw.mean(),np.sqrt((Dw**2).mean())))
# per-joint: каково отклонение rest у разных костей? 
names=[j['name'] for j in env.r.joints]
m=np.abs(Qs[0]-q0); top=np.argsort(-m)[:8]
print("top joints stand-ref vs rest:",[(names[i],round(float(m[i]),2)) for i in top])
print("sample q0 (rest):", dict(zip(names[:4], np.round(q0[:4],3))), "stand ref frame0:", dict(zip(names[:4], np.round(Qs[0][:4],3))))
