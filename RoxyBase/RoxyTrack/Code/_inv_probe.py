import sys, json, os
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
ROOT=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'; BC=os.path.join(ROOT,'Data','bc')
env=RoxyTrackEnv(); m=env.m; names=[j['name'] for j in env.r.joints]
cands=json.load(open(os.path.join(BC,'stable_candidates_v2.json'),encoding='utf-8'))['selected_clips']
row=cands[0]
d=np.load(row['npz'],allow_pickle=True)
print('keys',list(d.keys())[:12])
Q=env.r.qpos_seq(d) if hasattr(env.r,'qpos_seq') else None
print('Q',None if Q is None else Q.shape)
