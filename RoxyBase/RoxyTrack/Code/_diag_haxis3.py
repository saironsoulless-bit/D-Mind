import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
import bvh2roxy_v2 as B
from roxy_model import Roxy, NAMES, qmul, qconj
r=Roxy()
d=np.load("walk1_v3.npz",allow_pickle=True); lq=np.asarray(d['local_quat'],float)
m=B.parse_bvh(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\raw\lafan1\lafan1\walk1_subject1.bvh",max_frames=900)
pos,rot,lrot=B.fk(m); idx={n:i for i,n in enumerate(m['joints'])}
src=idx['LeftForeArm']; b="Left Elbow"; j=NAMES.index(b)
def norm(h):
    return -h if h[3]<0 else h
D0=norm(qmul(qconj(r.rest_local[b]),lq[0,j]))
print("target axes:")
for t in (20,50,100,200):
    h=norm(qmul(qconj(D0),norm(qmul(qconj(r.rest_local[b]),lq[t,j]))))
    print("  t%3d ang %.1f axis %s"%(t,np.degrees(2*np.arccos(np.clip(abs(h[3]),-1,1))),np.round(h[:3]/max(np.linalg.norm(h[:3]),1e-9),2)))
q0=norm(lrot[75,src])
print("source axes:")
for t in (20,50,100,200):
    h=norm(B.qmul(B.qconj(q0),lrot[75+t,src])); print("  t%3d ang %.1f axis %s"%(t,np.degrees(2*np.arccos(np.clip(abs(h[3]),-1,1))),np.round(h[:3]/max(np.linalg.norm(h[:3]),1e-9),2)))
