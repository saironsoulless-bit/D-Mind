import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, json
from bvh2roxy_v3 import retarget_bvh_v3
from roxy_model import NAMES, qmul, qconj
sk=json.load(open(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\roxy_skeleton.json",encoding="utf-8"))
def qrot(q,v):
    x,y,z,w=q; vx,vy,vz=v
    ix=w*vx+y*vz-z*vy; iy=w*vy+z*vx-x*vz; iz=w*vz+x*vy-y*vx; iw=-x*vx-y*vy-z*vz
    return np.array([ix*w+iw*-x+iy*-z-iz*-y, iy*w+iw*-y+iz*-x-ix*-z, iz*w+iw*-z+ix*-y-iy*-x])
r=retarget_bvh_v3(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\raw\lafan1\lafan1\walk1_subject1.bvh','LAFAN1',max_frames=900,fps_out=30.0)
wq=np.asarray(r['world_quat'],float); T=len(wq)
for b in ("Left Foot","Right Foot"):
    i=NAMES.index(b); q0=np.array(sk[b]["worldQuat"],float)
    D=qmul(wq[:,i],np.broadcast_to(qconj(q0),(T,4)))
    n=np.array([qrot(D[t],np.array([0.,-1.,0.])) for t in range(T)])
    nm=n.mean(0); print("%s mean n vector %s (tilt %.1f), tilt mean %.1f"% (b,np.round(nm,3),np.degrees(np.arccos(np.clip(-nm[1]/np.linalg.norm(nm),-1,1))),np.degrees(np.arccos(np.clip(-n[:,1],-1,1))).mean()))
