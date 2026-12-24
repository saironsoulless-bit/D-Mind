import sys, json
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
env=RoxyTrackEnv()
c=json.load(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\candidates_v3_classified.json',encoding='utf-8'))['clips']
rng=np.random.default_rng(11)
print("clip | full_disp | median 60f-window ref_dx | frac<0.2 | Q vs npz root check")
for x in c:
    env._cache.clear(); env.set_clip(x['npz']); T=env.T; Q=env.Q
    d=np.load(x['npz'],allow_pickle=True); rp=np.asarray(d['root_pos'],float)
    w=[]
    for _ in range(55):
        f0=int(rng.integers(0,max(1,T-61))); w.append(float(np.hypot(Q[f0+60][0]-Q[f0][0],Q[f0+60][2]-Q[f0][2])))
    qdiff=float(np.abs(Q[:,0:3]-rp).max())
    print("%-11s %-38s full %5.2f med60 %5.2f frac<.2 %.2f Q-root diff %.4f"%(x['dataset'],x['clip_id'][-38:],x['ref_disp'],np.median(w),np.mean(np.array(w)<0.2),qdiff))
