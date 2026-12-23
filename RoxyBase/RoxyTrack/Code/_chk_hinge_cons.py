import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, json
from roxy_model import Roxy, NAMES, qmul, qconj
import hinge_align as HA
r=Roxy()
d=np.load("_walk1_hinge.npz",allow_pickle=True); lq=np.asarray(d['local_quat'],float)
aX=np.array([x for x in r.joints if x['bone']=="Left Elbow"][0]['vec'])
D=qmul(qconj(r.rest_local["Left Elbow"]),lq[:,NAMES.index("Left Elbow")])
print("direct proj_err on saved npz elbow:", HA.proj_err(D[::5],aX))
A=r.angles_from_local(lq[:5])
i=r.joints.index([x for x in r.joints if x['bone']=="Left Elbow"][0])
print("angles first 5:",np.round(A[:5,i],3))
# reconstruct D from angle: rotation about aX by angle (since A is negated and axis negated)
th=A[:5,i]
def qx(ax,t): return np.r_[ax*np.sin(t/2),np.cos(t/2)]
Dm=np.stack([HA.qm(qconj(r.rest_local["Left Elbow"]),np.r_[...]) for t in th]) if False else None
Dm=np.array([qx(aX,t) for t in th])
print("recon err deg:",np.round(np.degrees(2*np.arccos(np.clip(np.abs(np.sum(D[:5]*Dm,axis=1)),0,1))),2))
print("D[0]",np.round(D[0],3),"Dm[0]",np.round(Dm[0],3))
