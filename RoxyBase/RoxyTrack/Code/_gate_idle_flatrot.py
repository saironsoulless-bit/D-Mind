import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, json
from roxy_model import Roxy, NAMES, qmul, qconj
r=Roxy(); sk=json.load(open(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\roxy_skeleton.json",encoding="utf-8"))
def qrot(q,v):
    x,y,z,w=q; vx,vy,vz=v
    ix=w*vx+y*vz-z*vy; iy=w*vy+z*vx-x*vz; iz=w*vz+x*vy-y*vx; iw=-x*vx-y*vy-z*vz
    return np.array([ix*w+iw*-x+iy*-z-iz*-y, iy*w+iw*-y+iz*-x-ix*-z, iz*w+iw*-z+ix*-y-iy*-x])
d=np.load(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v3\npz\SomaUniform\034550.npz',allow_pickle=True)
wq=np.asarray(d['world_quat'],float); T=len(wq)
for b in ("Left Foot","Right Foot"):
    i=NAMES.index(b); q0=np.array(sk[b]["worldQuat"],float)
    D=qmul(wq[:,i],np.broadcast_to(qconj(q0),(T,4)))
    n=qrot(D[0],np.array([0.,-1.,0.]))
    print(b,"sole normal at f0",np.round(n,3),"tilt %.1f deg"%np.degrees(np.arccos(np.clip(-n[1],-1,1))))
    # required rotation from n to (0,-1,0)
    u=np.cross(n,np.array([0.,-1.,0.])); s=np.linalg.norm(u); c=n@np.array([0.,-1.,0.])
    if s>1e-9:
        ax=u/s; ang=np.arctan2(s,c)
        print("   rot axis",np.round(ax,3),"angle %.1f deg"%np.degrees(ang))
