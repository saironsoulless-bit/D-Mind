import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, json
from roxy_model import Roxy, NAMES, qmul, qconj
def qrot(q,v):
    x,y,z,w=q[...,0],q[...,1],q[...,2],q[...,3]; vx,vy,vz=v[...,0],v[...,1],v[...,2]
    ix=w*vx+y*vz-z*vy; iy=w*vy+z*vx-x*vz; iz=w*vz+x*vy-y*vx; iw=-x*vx-y*vy-z*vz
    return np.stack([ix*w+iw*-x+iy*-z-iz*-y, iy*w+iw*-y+iz*-x-ix*-z, iz*w+iw*-z+ix*-y-iy*-x],-1)
r=Roxy(); sk=json.load(open(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\roxy_skeleton.json",encoding="utf-8"))
for tag,path in (("idle",r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v3\npz\SomaUniform\034550.npz'),("walk1","walk1_v3.npz")):
    d=np.load(path,allow_pickle=True); wq=np.asarray(d['world_quat'],float)
    out=[]
    for b in ("Left Foot","Right Foot"):
        i=NAMES.index(b); q0=np.array(sk[b]["worldQuat"])
        D=qmul(wq[:,i],np.broadcast_to(qconj(q0),(len(wq),4)))
        n=qrot(D,np.broadcast_to(np.array([0.,-1.,0.]),(len(wq),3)))
        tilt=np.degrees(np.arccos(np.clip(-n[:,1],-1,1)))
        out.append((tilt.mean(),tilt.min(),tilt.max()))
    print("%-6s sole tilt from horizontal (deg): L mean %.1f [%.1f..%.1f]  R mean %.1f [%.1f..%.1f]"%(tag,*out[0],*out[1]))
