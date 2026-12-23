import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, json
import bvh2roxy_v2 as B
from roxy_model import Roxy, NAMES, qmul, qconj
r=Roxy()
sk=json.load(open(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\roxy_skeleton.json",encoding="utf-8"))
def qrot(q,v):
    x,y,z,w=q; vx,vy,vz=v
    ix=w*vx+y*vz-z*vy; iy=w*vy+z*vx-x*vz; iz=w*vz+x*vy-y*vx; iw=-x*vx-y*vy-z*vz
    return np.array([ix*w+iw*-x+iy*-z-iz*-y, iy*w+iw*-y+iz*-x-ix*-z, iz*w+iw*-z+ix*-y-iy*-x])
m=B.parse_bvh(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\raw\lafan1\lafan1\walk1_subject1.bvh",max_frames=200)
pos,rot,lrot=B.fk(m); idx={n:i for i,n in enumerate(m['joints'])}
src_el=idx['LeftForeArm']; src_arm=idx['LeftArm']
# source hinge axis local (from fk lrot delta)
d=B.qmul(lrot[150,src_el],B.qconj(lrot[0,src_el])); ax_src=d[:3]/np.linalg.norm(d[:3]); print("src hinge axis local",np.round(ax_src,3))
A_src=qrot(rot[0,src_el],ax_src); print("A_src world rest",np.round(A_src,3))
# source bone dir world rest
v_src=pos[0,idx['LeftHand']]-pos[0,idx['LeftForeArm']]; v_src/=np.linalg.norm(v_src); print("v_src",np.round(v_src,3),"dot A",round(float(A_src@v_src),3))
aX=np.array([x for x in r.joints if x['bone']=='Left Elbow'][0]['vec'])
wqe=np.array(sk['Left Elbow']['worldQuat']); A_tgt=qrot(wqe,aX); print("A_tgt world rest",np.round(A_tgt,3))
v_tgt=np.array(sk['Left Hand']['worldPos'])-np.array(sk['Left Elbow']['worldPos']); v_tgt/=np.linalg.norm(v_tgt); print("v_tgt",np.round(v_tgt,3),"dot A",round(float(A_tgt@v_tgt),3))
print("angle A_src vs A_tgt %.1f"%np.degrees(np.arccos(np.clip(A_src@A_tgt,-1,1))))
# up ref frames
def frame(v,ref):
    v=v/np.linalg.norm(v); u=ref-v*(ref@v); u/=np.linalg.norm(u); w=np.cross(v,u); return np.stack([v,u,w],1)
up=np.array([0,1.,0])
Fs=frame(v_src,up); Ft=frame(v_tgt,up); R=Fs@Ft.T
print("R*A_tgt",np.round(R@A_tgt,3),"vs A_src",np.round(A_src,3),"angle %.1f"%np.degrees(np.arccos(np.clip((R@A_tgt)@A_src,-1,1))))
print("A_tgt in tgt frame coords",np.round(Ft.T@A_tgt,2), " A_src in src frame coords",np.round(Fs.T@A_src,2))
