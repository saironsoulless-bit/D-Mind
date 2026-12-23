import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from roxy_model import Roxy, NAMES
r=Roxy()
for tag,path in (("before","walk1_v3.npz"),("after","_walk1_hinge.npz")):
    d=np.load(path,allow_pickle=True); Q,A=r.qpos_seq(d)
    bids=[r.m.body(n.replace(' ','_')).id for n in NAMES]
    T=min(len(Q),400); err=np.zeros((T,21)); derr=np.zeros((T,4))
    pairs=[("Left Elbow","Left Hand",0),("Right Elbow","Right Hand",1),("Left Knee","Left Foot",2),("Right Knee","Right Foot",3)]
    for t in range(T):
        r.d.qpos[:]=Q[t]; r.mj.mj_forward(r.m,r.d)
        for i,n in enumerate(NAMES):
            q=r.d.xquat[bids[i]]; w=np.asarray(d['world_quat'][t,i])
            err[t,i]=np.degrees(2*np.arccos(np.clip(abs(np.dot(q[1:4],w[:3])+q[0]*w[3]),-1,1)))
        for b,ch,k in pairs:
            ib=NAMES.index(b); ich=NAMES.index(ch)
            dm=r.d.xpos[bids[ich]]-r.d.xpos[bids[ib]]; dm/=np.linalg.norm(dm)
            wp=np.asarray(d['world_pos'][t]); dn=wp[ich]-wp[ib]; dn/=np.linalg.norm(dn)
            derr[t,k]=np.degrees(np.arccos(np.clip(dm@dn,-1,1)))
    print("%s: elbow L %.1f/%.1f R %.1f/%.1f | knee L %.1f R %.1f | dirL %.1f dirR %.1f dirKneeL %.1f dirKneeR %.1f"%(
        tag, err[:,NAMES.index("Left Elbow")].mean(), err[:,NAMES.index("Left Elbow")].max(),
        err[:,NAMES.index("Right Elbow")].mean(), err[:,NAMES.index("Right Elbow")].max(),
        err[:,NAMES.index("Left Knee")].mean(), err[:,NAMES.index("Right Knee")].mean(),
        derr[:,0].mean(),derr[:,1].mean(),derr[:,2].mean(),derr[:,3].mean()))
