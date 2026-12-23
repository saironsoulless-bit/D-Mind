import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from roxy_model import Roxy, NAMES, qmul, qconj
r=Roxy()
d=np.load("walk1_v3.npz",allow_pickle=True); lq=np.asarray(d['local_quat'],float)
b="Left Elbow"; j=NAMES.index(b)
D=[qmul(qconj(r.rest_local[b]),lq[t,j]) for t in (0,20,50,100,200)]
for t,Dt in zip((20,50,100,200),D[1:]):
    h=qmul(qconj(D[0]),Dt); ax=h[:3]/max(np.linalg.norm(h[:3]),1e-9)
    print("t%3d h angle %.1f axis %s"%(t,np.degrees(2*np.arccos(np.clip(abs(h[3]),-1,1))),np.round(ax,2)))
# source hinge angle from lrot for comparison
import bvh2roxy_v2 as B
m=B.parse_bvh(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\raw\lafan1\lafan1\walk1_subject1.bvh",max_frames=900)
pos,rot,lrot=B.fk(m); idx={n:i for i,n in enumerate(m['joints'])}
src=idx['LeftForeArm']; q0=lrot[0,src]
for t in (20,50,100,200):
    # trimmed frame t corresponds to source frame ~ 75 + t*4 (30fps from 120fps) -- just probe raw source at t*4+75
    fs=min(899,75+t*4); h=B.qmul(B.qconj(q0),lrot[fs,src]); ax=h[:3]/max(np.linalg.norm(h[:3]),1e-9)
    print("source f%3d h angle %.1f axis %s"%(fs,np.degrees(2*np.arccos(np.clip(abs(h[3]),-1,1))),np.round(ax,2)))
