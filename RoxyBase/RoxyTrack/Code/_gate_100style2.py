import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, csv, random
from roxy_model import Roxy, NAMES
r=Roxy()
man=list(csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\dataset_manifest.csv',encoding='utf-8')))
pool=[m for m in man if m['dataset']=='100STYLE']; random.seed(11); pick=random.sample(pool,20)
bids=[r.m.body(x.replace(' ','_')).id for x in NAMES]
bad=[NAMES.index(x) for x in ("Left Elbow","Right Elbow","Left Hand","Right Hand")]
allerr=[]; gooderr=[]
for m in pick:
    d=np.load(m['npz'],allow_pickle=True); wq=np.asarray(d['world_quat'],float); Q,A=r.qpos_seq(d); T=len(Q)
    for t in range(0,min(T,80),4):
        r.d.qpos[:]=Q[t]; r.mj.mj_forward(r.m,r.d)
        for i,x in enumerate(NAMES):
            q=r.d.xquat[bids[i]]; w=wq[t,i]
            e=np.degrees(2*np.arccos(np.clip(abs(np.dot(q[1:4],w[:3])+q[0]*w[3]),-1,1)))
            allerr.append(e)
            if i not in bad: gooderr.append(e)
print("100STYLE orient err: all mean %.1f | без elbow/hand mean %.1f max %.1f"%(np.mean(allerr),np.mean(gooderr),np.max(gooderr)))
