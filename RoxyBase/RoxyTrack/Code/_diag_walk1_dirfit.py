import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, json
from roxy_model import Roxy, NAMES, qmul, qconj
r=Roxy()
sk=json.load(open(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\roxy_skeleton.json",encoding="utf-8"))
def qrot(q,v):
    x,y,z,w=q; vx,vy,vz=v
    ix=w*vx+y*vz-z*vy; iy=w*vy+z*vx-x*vz; iz=w*vz+x*vy-y*vx; iw=-x*vx-y*vy-z*vz
    return np.array([ix*w+iw*-x+iy*-z-iz*-y, iy*w+iw*-y+iz*-x-ix*-z, iz*w+iw*-z+ix*-y-iy*-x])
def rotq(a,th): return np.r_[a*np.sin(th/2),np.cos(th/2)]
d=np.load("walk1_v3.npz",allow_pickle=True); lq=np.asarray(d['local_quat'],float)
b="Left Elbow"; j=NAMES.index(b); aX=np.array([x for x in r.joints if x['bone']==b][0]['vec'])
wqe=np.array(sk[b]["worldQuat"]); d0=qrot(qconj(wqe), np.array(sk["Left Hand"]["worldPos"])-np.array(sk[b]["worldPos"])); d0/=np.linalg.norm(d0)
ep=[];ef=[]
for t in range(0,len(lq),10):
    D=qmul(qconj(r.rest_local[b]),lq[t,j]); d1=qrot(D,d0)
    phi=2*np.arctan2(D[:3]@aX, D[3]); ep.append(np.degrees(np.arccos(np.clip(qrot(rotq(aX,phi),d0)@d1,-1,1))))
    p0=d0-(d0@aX)*aX; p1=d1-(d1@aX)*aX
    phi2=np.arctan2(np.cross(p0,p1)@aX, p0@p1); ef.append(np.degrees(np.arccos(np.clip(qrot(rotq(aX,phi2),d0)@d1,-1,1))))
print("walk1 elbow: proj dir err mean %.1f max %.1f | dir-fit mean %.1f max %.1f"%(np.mean(ep),np.max(ep),np.mean(ef),np.max(ef)))
