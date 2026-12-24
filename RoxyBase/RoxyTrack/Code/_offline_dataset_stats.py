import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, csv
from track_env import RoxyTrackEnv, bad_clip_ids
env=RoxyTrackEnv(); m=env.m
man=list(csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\dataset_manifest.csv',encoding='utf-8')))
bad=bad_clip_ids()
walk=[r for r in man if ('walk' in r['clip_id'].lower() or 'Walking' in r['clip_id']) and r['dataset']!='100STYLE' and r['clip_id'] not in bad]
print("walk-like clips:",len(walk))
rng=np.random.default_rng(0); pick=walk if len(walk)<=220 else list(rng.choice(walk,220,replace=False))
rows=[]
for r in pick:
    try:
        env._cache.clear(); env.set_clip(r['npz']); T=env.T
        if T<40: continue
        ts=list(range(0,T,max(1,T//25)))
        ms=[env.ref_margin(t) for t in ts]; ns=[env.ref_ncon(t) for t in ts]
        Q=env.Q; v=np.linalg.norm((Q[min(len(Q)-1,ts[1])][0:3]-Q[ts[0]][0:3]))*30 if len(ts)>1 else 0
        rows.append((r['dataset'],r['clip_id'],float(np.mean(ms)),float(np.mean(np.array(ms)>0)),float(np.mean(ns)),float(np.mean(np.array(ns)>=2)),float(v)))
    except Exception: pass
rows.sort(key=lambda x:(-x[4], x[6]))
print("%-12s %-44s margin>0  ncon>=2  speed"%("dataset","clip"))
for x in rows[:22]: print("%-12s %-44s %.2f     %.2f     %.2f"%(x[0],x[1][:44],x[3],x[5],x[6]))
stable=[x for x in rows if x[3]>0.5 and x[5]>0.5 and x[6]<0.8]
print("STABLE candidates (margin>0>50%%, ncon>=2>50%%, speed<0.8): %d"%len(stable))
for x in stable[:20]: print("   ",x[1], "margin>0 %.2f ncon>=2 %.2f speed %.2f"%(x[3],x[5],x[6]))
json_out=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stable_candidates.json'
import json; json.dump([{"dataset":x[0],"clip_id":x[1],"margin_mean":x[2],"frac_margin_pos":x[3],"ncon":x[4],"frac_double":x[5],"speed":x[6]} for x in stable[:30]],open(json_out,'w'),indent=1)
