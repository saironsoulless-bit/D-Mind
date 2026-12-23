import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, csv, random
from roxy_model import Roxy, NAMES
r=Roxy()
man=list(csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\dataset_manifest.csv',encoding='utf-8')))
pool=[m for m in man if m['dataset']=='100STYLE']; random.seed(11); pick=random.sample(pool,20)
cl={}
for m in pick[:8]:
    d=np.load(m['npz'],allow_pickle=True); Q,A=r.qpos_seq(d)
    for i,j in enumerate(r.joints):
        c=((A[:,i]<=r.lo[i]+1e-9)|(A[:,i]>=r.hi[i]-1e-9)).mean()
        if c>0.05: cl[j['name']]=max(cl.get(j['name'],0),float(c))
for k,v in sorted(cl.items(), key=lambda kv:-kv[1])[:12]: print("  %-16s clip %.0f%%"%(k,v*100))
