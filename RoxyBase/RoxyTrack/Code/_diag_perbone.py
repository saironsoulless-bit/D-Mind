import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, csv
from roxy_model import Roxy, NAMES
r=Roxy()
man=list(csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v3\dataset_manifest.csv',encoding='utf-8')))
row=[m for m in man if m['dataset']=='LAFAN1'][0]
print(row['clip_id'])
d=np.load(row['npz'],allow_pickle=True); Q,A=r.qpos_seq(d)
bids=[r.m.body(n.replace(' ','_')).id for n in NAMES]
T=min(120,len(Q)); err=np.zeros((T,21))
for t in range(T):
    r.d.qpos[:]=Q[t]; r.mj.mj_forward(r.m,r.d)
    for i,n in enumerate(NAMES):
        q=r.d.xquat[bids[i]]; w=np.asarray(d['world_quat'][t,i])
        err[t,i]=np.degrees(2*np.arccos(np.clip(abs(np.dot(q[1:4],w[:3])+q[0]*w[3]),-1,1)))
for i,n in enumerate(NAMES):
    print("%-14s err mean %5.1f max %6.1f"%(n,err[:,i].mean(),err[:,i].max()))
