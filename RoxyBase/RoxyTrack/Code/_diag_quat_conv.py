import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from roxy_model import Roxy, NAMES
r=Roxy(); d=np.load(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\npz\LAFAN1\000065.npz',allow_pickle=True)
Q,A=r.qpos_seq(d); wq=np.asarray(d['world_quat'],float)
r.d.qpos[:]=Q[0]; r.mj.mj_forward(r.m,r.d)
b=[r.m.body(n.replace(' ','_')).id for n in NAMES]
print("xquat Hips", np.round(r.d.xquat[b[0]],3), " world_quat[0][Hips]", np.round(wq[0,0],3))
print("xquat Chest", np.round(r.d.xquat[b[2]],3), " wq Chest", np.round(wq[0,2],3))
for conv in ('wxyz','xyzw'):
    e=[]
    for i in range(21):
        q=r.d.xquat[b[i]]; w=wq[0,i]
        if conv=='wxyz': a=abs(q[0]*w[0]+q[1]*w[1]+q[2]*w[2]+q[3]*w[3])
        else: a=abs(q[0]*w[3]+q[1]*w[0]+q[2]*w[1]+q[3]*w[2])
        e.append(np.degrees(2*np.arccos(np.clip(a,-1,1))))
    print(conv,'mean err %.1f max %.1f'%(np.mean(e),np.max(e)))
