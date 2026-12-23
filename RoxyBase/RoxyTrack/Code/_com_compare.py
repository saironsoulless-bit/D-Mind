import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import json, numpy as np
sk=json.load(open(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\roxy_skeleton.json",encoding="utf-8"))
mi=json.load(open("mesh_inertia_21.json"))["bones"]
from roxy_model import Roxy, NAMES
r=Roxy()
def qrot(q,v):
    x,y,z,w=q; vx,vy,vz=v
    ix=w*vx+y*vz-z*vy; iy=w*vy+z*vx-x*vz; iz=w*vz+x*vy-y*vx; iw=-x*vx-y*vy-z*vz
    return np.array([ix*w+iw*-x+iy*-z-iz*-y, iy*w+iw*-y+iz*-x-ix*-z, iz*w+iw*-z+ix*-y-iy*-x])
tot=0; com=np.zeros(3)
for n in NAMES:
    m=mi[n]["mass"]; c=np.array(sk[n]["worldPos"],float)+qrot(np.array(sk[n]["worldQuat"],float),np.array(mi[n]["com"],float))
    com+=m*c; tot+=m
print("mesh-CoM rest (world):",np.round(com/tot,4),"height %.4f"%(com/tot)[1])
# current model CoM
d=r.d; d.qpos[:]=r.m.qpos0; r.mj.mj_forward(r.m,d)
print("model CoM (current, midpoint inertia):",np.round(d.subtree_com[1],4))
