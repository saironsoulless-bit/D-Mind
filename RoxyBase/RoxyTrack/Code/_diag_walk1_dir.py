import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, json
from roxy_model import Roxy, NAMES, qmul, qconj
r=Roxy()
sk=json.load(open(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\roxy_skeleton.json",encoding="utf-8"))
def qrot(q,v):
    x,y,z,w=q; vx,vy,vz=v
    ix=w*vx+y*vz-z*vy; iy=w*vy+z*vx-x*vz; iz=w*vz+x*vy-y*vx; iw=-x*vx-y*vy-z*vz
    return np.array([ix*w+iw*-x+iy*-z-iz*-y, iy*w+iw*-y+iz*-x-ix*-z, iz*w+iw*-z+ix*-y-iy*-x])
d=np.load("walk1_v3.npz",allow_pickle=True); lq=np.asarray(d['local_quat'],float)
b="Left Elbow"; j=NAMES.index(b); jd=[x for x in r.joints if x['bone']==b][0]; aX=np.array(jd['vec'])
wqe=np.array(sk[b]["worldQuat"]); d0=qrot(qconj(wqe), np.array(sk["Left Hand"]["worldPos"])-np.array(sk[b]["worldPos"])); d0/=np.linalg.norm(d0)
errs=[];degs=[]
for t in range(0,len(lq),20):
    D=qmul(qconj(r.rest_local[b]),lq[t,j]); d1=qrot(D,d0)
    phi=2*np.arctan2(D[:3]@aX, D[3]); dp=qrot(np.r_[aX*np.sin(phi/2),np.cos(phi/2)],d0)
    errs.append(np.degrees(np.arccos(np.clip(dp@d1,-1,1)))); degs.append(np.degrees(2*np.arccos(np.clip(abs(D[3]),-1,1))))
print("walk1 Left Elbow: proj dir err mean %.1f max %.1f | D angle mean %.1f max %.1f"%(np.mean(errs),np.max(errs),np.mean(degs),np.max(degs)))
print("first 10 dir errs",np.round(errs[:10],1))
print("first 10 D angles",np.round(degs[:10],1))
