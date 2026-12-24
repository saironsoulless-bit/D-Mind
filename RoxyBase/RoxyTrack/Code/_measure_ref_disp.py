import sys, json
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
env=RoxyTrackEnv()
cands=json.load(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stable_candidates_v2.json'))['selected_clips']
print("candidate ref displacement (m): total over clip | over first 1.5s (45f) | over 2s (60f)")
rows=[]
for c in cands:
    env._cache.clear(); env.set_clip(c['npz']); T=env.T; Q=env.Q
    full=float(np.hypot(Q[T-1][0]-Q[0][0], Q[T-1][2]-Q[0][2]))
    d45=float(np.hypot(Q[min(45,T-1)][0]-Q[0][0], Q[min(45,T-1)][2]-Q[0][2]))
    d60=float(np.hypot(Q[min(60,T-1)][0]-Q[0][0], Q[min(60,T-1)][2]-Q[0][2]))
    # максимальный сдвиг за окно 45 кадров по всем стартам
    mx=0
    for s in range(0, max(1,T-46), 5):
        mx=max(mx, float(np.hypot(Q[s+45][0]-Q[s][0], Q[s+45][2]-Q[s][2])))
    rows.append((c['dataset'],c['clip_id'][-50:],full,d45,d60,mx))
    print("%-11s %-45s full %.2f 45f %.2f 60f %.2f max45win %.2f"%(c['dataset'],c['clip_id'][-45:],full,d45,d60,mx))
print("---")
print("frac candidates with full<0.3m (in-place): %.2f"%np.mean([r[2]<0.3 for r in rows]))
print("frac with 45f disp<0.05m at start: %.2f"%np.mean([r[3]<0.05 for r in rows]))
