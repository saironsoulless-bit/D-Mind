import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from roxy_model import Roxy, NAMES
r=Roxy(); d=np.load(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\npz\LAFAN1\000065.npz',allow_pickle=True)
Q,A=r.qpos_seq(d); wq=np.asarray(d['world_quat'],float)[:,:,[3,0,1,2]]
r.d.qpos[:]=Q[0]; r.mj.mj_forward(r.m,r.d)
b=[r.m.body(n.replace(' ','_')).id for n in NAMES]
per=[]
for i,n in enumerate(NAMES):
    q=r.d.xquat[b[i]]; w=wq[0,i]; a=abs(np.dot(q,w)); per.append((n,np.degrees(2*np.arccos(np.clip(a,-1,1)))))
print("per-bone rot err at frame0:")
for n,e in per[:8]: print("  %-14s %.1f"%(n,e))
print('  ...')
print("mean %.1f"%np.mean([e for _,e in per]))
# maybe world_quat is the TARGET orientation while model xquat is body frame with rest offset? compare via C_b (rest quat)
import json
sk=json.load(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\roxy_skeleton.json',encoding='utf-8'))
for n in ('Hips','Chest','Left Foot'):
    i=NAMES.index(n); print(n,'model xquat',np.round(r.d.xquat[b[i]],3),'npz wq',np.round(wq[0,i],3),'skel rest',np.round(sk[n]['worldQuat'],3))

