import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
import bvh2roxy_v2 as B
from roxy_model import Roxy, NAMES, qmul, qconj
r=Roxy()
d=np.load("walk1_v3.npz",allow_pickle=True); lq=np.asarray(d['local_quat'],float)
m=B.parse_bvh(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\raw\lafan1\lafan1\walk1_subject1.bvh",max_frames=900)
pos,rot,lrot=B.fk(m); idx={n:i for i,n in enumerate(m['joints'])}
src=idx['LeftForeArm']; b="Left Elbow"; j=NAMES.index(b)
D=[qmul(qconj(r.rest_local[b]),lq[t,j]) for t in (0,20,50,100,200)]
print("target:")
for t,dt in zip((20,50,100,200),D[1:]):
    h=qmul(qconj(D[0]),dt); print("  t%3d h angle %.1f axis %s"%(t,np.degrees(2*np.arccos(np.clip(abs(h[3]),-1,1))),np.round(h[:3]/max(np.linalg.norm(h[:3]),1e-9),2)))
q0=lrot[75,src]
print("source (f=75+t):")
for t in (20,50,100,200):
    fs=75+t; h=B.qmul(B.qconj(q0),lrot[fs,src]); print("  f%3d h angle %.1f axis %s"%(fs,np.degrees(2*np.arccos(np.clip(abs(h[3]),-1,1))),np.round(h[:3]/max(np.linalg.norm(h[:3]),1e-9),2)))
