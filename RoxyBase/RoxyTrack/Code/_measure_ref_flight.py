import sys, json
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
env=RoxyTrackEnv()
cands=json.load(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stable_candidates_v2.json'))['selected_clips']
print("(a) flight% и ncon референсов кандидатов:")
allfl=[]; allnc=[]
for c in cands:
    env._cache.clear(); env.set_clip(c['npz']); T=env.T
    ns=np.array([env.ref_ncon(t) for t in range(0,T,3)])
    fl=float((ns==0).mean()); allfl.append(fl); allnc.append(float(ns.mean()))
    print("  %-11s %-42s fl %.3f ncon %.2f  hist %s"%(c['dataset'],c['clip'][-42:] if 'clip' in c else c['clip_id'][-42:],fl,ns.mean(),np.bincount(ns,minlength=7)[:7]))
print("MEAN ref flight: %.4f  mean ncon: %.2f"%(np.mean(allfl),np.mean(allnc)))
json.dump({"per_clip":[{"clip_id":c['clip_id'],"ref_flight":f,"ref_ncon":n} for c,f,n in zip(cands,allfl,allnc)],
           "mean_ref_flight":float(np.mean(allfl)),"mean_ref_ncon":float(np.mean(allnc))},
          open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\ref_flight_candidates.json','w'),indent=1)
