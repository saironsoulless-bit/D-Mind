import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, csv
from track_env import RoxyTrackEnv
env=RoxyTrackEnv()
man=list(csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\dataset_manifest.csv',encoding='utf-8')))
for pref in ('SomaUniform/210531/jump_and_land_heavy_001/A001','LAFAN1/walk1_subject1'):
    row=[r for r in man if r['clip_id'].startswith(pref)][0]
    env._cache.clear(); env.set_clip(row['npz']); env.reset(frame=0)
    T=env.T; ns=[env.ref_ncon(t) for t in range(0,T,3)]
    ns=np.array(ns)
    print("%-22s T=%d: ncon_ref mean %.2f, min %d, frac zero %.2f, hist %s"%(pref[:22],T,ns.mean(),ns.min(),(ns==0).mean(),np.bincount(ns,minlength=7)[:7]))
