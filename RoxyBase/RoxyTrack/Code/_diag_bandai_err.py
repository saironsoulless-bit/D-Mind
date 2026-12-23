import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, csv
from roxy_model import Roxy, NAMES, qmul, qconj
r=Roxy()
man=list(csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v3\dataset_manifest.csv',encoding='utf-8')))
row=[m for m in man if m['dataset']=='BandaiNamco'][0]
print(row['clip_id'])
d=np.load(row['npz'],allow_pickle=True); Q,A=r.qpos_seq(d)
bids=[r.m.body(n.replace(' ','_')).id for n in NAMES]
T=min(60,len(Q)); err=np.zeros((T,21))
for t in range(T):
    r.d.qpos[:]=Q[t]; r.mj.mj_forward(r.m,r.d)
    for i,n in enumerate(NAMES):
        q=r.d.xquat[bids[i]]; w=np.asarray(d['world_quat'][t,i])
        err[t,i]=np.degrees(2*np.arccos(np.clip(abs(np.dot(q[1:4],w[:3])+q[0]*w[3]),-1,1)))
for i,n in enumerate(NAMES):
    if err[:,i].mean()>0.5: print("%-14s err mean %5.1f max %6.1f"%(n,err[:,i].mean(),err[:,i].max()))
# elbow detail frame 0
b="Left Elbow"; j=NAMES.index(b); jd=[x for x in r.joints if x['bone']==b][0]
D=qmul(qconj(r.rest_local[b]),np.asarray(d['local_quat'],float)[0,j]); print("D",np.round(D,3),"aX",np.round(jd['vec'],3),"angle",round(float(np.degrees(2*np.arccos(np.clip(abs(D[3]),-1,1)))),1))
print("A elbow f0", [round(float(x),3) for x in A[0,r.joints.index(jd)]])
