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
m=B.parse_bvh(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\raw\lafan1\lafan1\walk1_subject1.bvh",max_frames=900)
pos,rot,lrot=B.fk(m); idx={n:i for i,n in enumerate(m['joints'])}
def frame(v,ref):
    v=v/np.linalg.norm(v); u=ref-v*(ref@v); u/=np.linalg.norm(u); w=np.cross(v,u); return np.stack([v,u,w],1)
b="Left Elbow"; src=idx['LeftForeArm']; wqt=np.array(sk[b]['worldQuat']); aX=np.array([x for x in r.joints if x['bone']==b][0]['vec'])
d=B.qmul(lrot[150,src],B.qconj(lrot[0,src])); axis_src=d[:3]/np.linalg.norm(d[:3])
v_src=pos[0,idx['LeftHand']]-pos[0,idx['LeftForeArm']]; v_src/=np.linalg.norm(v_src)
v_tgt=np.array(sk['Left Hand']['worldPos'])-np.array(sk['Left Elbow']['worldPos']); v_tgt/=np.linalg.norm(v_tgt)
A_src=qrot(rot[0,src],axis_src); A_tgt=qrot(wqt,aX)
print("A_src",np.round(A_src,2),"A_tgt",np.round(A_tgt,2),"dot %.2f"%(A_src@A_tgt))
for sgn in (+1,-1):
    Rs=np.stack([v_src,sgn*A_src,np.cross(v_src,sgn*A_src)],1); Rt=np.stack([v_tgt,A_tgt,np.cross(v_tgt,A_tgt)],1)
    Rh=Rs@Rt.T
    Cc=qmul(qmul(qconj(rot[0,src]),B.matrix_to_quat(Rh)), wqt)
    hax=qrot(qconj(Cc), axis_src)
    print("sign",sgn,"h axis angle to aX %.1f"%(np.degrees(np.arccos(np.clip(abs(hax@aX),-1,1)))))
