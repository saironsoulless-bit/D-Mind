import numpy as np, csv, os
V4=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4'
rows=[r for r in csv.DictReader(open(os.path.join(V4,'dataset_manifest.csv'),encoding='utf-8'))]
import random
random.seed(5)
sample=random.sample(rows,1500)
bad=[]
for r in sample:
    d=np.load(r['npz'],allow_pickle=True); rp=np.asarray(d['root_pos'],float)
    if np.abs(rp).max()>50 or not np.isfinite(rp).all(): bad.append((r['dataset'],r['clip_id'][:50],float(np.abs(rp).max())))
print("checked",len(sample),"bad",len(bad))
for b in bad[:10]: print("  ",b)
