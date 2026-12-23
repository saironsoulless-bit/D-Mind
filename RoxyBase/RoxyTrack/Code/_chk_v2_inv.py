import numpy as np
V=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code"
d=np.load(V+r"\walk1_v2.npz",allow_pickle=True); n=[str(x) for x in d["names"]]; wq=d["world_quat"].astype(float); wp=d["world_pos"].astype(float)
T=len(wp)
up=wp[:,4]-wp[:,0]; tilt=np.degrees(np.arccos(np.clip(up[:,1]/np.linalg.norm(up,axis=1),-1,1)))
print("tilt deg: min %.1f mean %.1f max %.1f"%(tilt.min(),tilt.mean(),tilt.max()))
def qrot(q,v):
    x,y,z,w=q[...,0],q[...,1],q[...,2],q[...,3]; vx,vy,vz=v[...,0],v[...,1],v[...,2]
    ix=w*vx+y*vz-z*vy; iy=w*vy+z*vx-x*vz; iz=w*vz+x*vy-y*vx; iw=-x*vx-y*vy-z*vz
    return np.stack([ix*w+iw*-x+iy*-z-iz*-y, iy*w+iw*-y+iz*-x-ix*-z, iz*w+iw*-z+ix*-y-iy*-x],-1)
# sole normal: foot local -Y direction in world (rest orientation)
import json
sk=json.load(open(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\roxy_skeleton.json",encoding="utf-8"))
for b in ("Left Foot","Right Foot"):
    rw=np.array(sk[b]["worldQuat"],float)
    # world rotation at rest relative to bone axis: sole normal in rest world = rw * (0,1,0)?
    # simpler: take rest world normal = (0,-1,0) rotated by delta = wq * conj(rw)
    x,y,z,w=wq[:,n.index(b),0],wq[:,n.index(b),1],wq[:,n.index(b),2],wq[:,n.index(b),3]
    dx,dy,dz,dw=x,y,z,w
    rx,ry,rz,rw_=rw
    # conj(rw)
    cx,cy,cz,cw=-rx,-ry,-rz,rw_
    ex=dw*cx+dx*cw+dy*cz-dz*cy; ey=dw*cy-dx*cz+dy*cw+dz*cx; ez=dw*cz+dx*cy-dy*cx+dz*cw; ew=dw*cw-dx*cx-dy*cy-dz*cz
    nrm=qrot(np.stack([ex,ey,ez,ew],-1), np.broadcast_to(np.array([0.,-1.,0.]),(T,3)))
    print(b,"sole normal y mean %.2f frac up %.2f"%(nrm[:,1].mean(),(nrm[:,1]>0).mean()))
print("Hips x range %.2f..%.2f  z range %.2f..%.2f"%(wp[:,0,0].min(),wp[:,0,0].max(),wp[:,0,2].min(),wp[:,0,2].max()))
print("LFoot y min %.2f RFoot y min %.2f"%(wp[:,15,1].min(),wp[:,19,1].min()))
