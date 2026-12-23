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
# source hinge axis local: from local rotation at a bent frame
d=B.qmul(lrot[150,src],B.qconj(lrot[0,src])); axis_src_local=d[:3]/np.linalg.norm(d[:3])
# rest-world axes
v_src=pos[0,idx['LeftHand']]-pos[0,idx['LeftForeArm']]; v_src/=np.linalg.norm(v_src)
v_tgt=np.array(sk['Left Hand']['worldPos'])-np.array(sk['Left Elbow']['worldPos']); v_tgt/=np.linalg.norm(v_tgt)
A_src=qrot(rot[0,src],axis_src_local); A_tgt=qrot(wqt,aX)
# hinge-aligned R: columns = [v, A, v x A]
Rs=np.stack([v_src,A_src,np.cross(v_src,A_src)],1); Rt=np.stack([v_tgt,A_tgt,np.cross(v_tgt,A_tgt)],1)
Rh=Rs@Rt.T
# C for child
qsrc_rest=rot[0,src]
Cc=qmul(qmul(qconj(qsrc_rest),B.matrix_to_quat(Rh)), wqt)
# check h' axis
hax=qrot(qconj(Cc), axis_src_local)   # conj(Cc) * axis
print("h' axis in local:",np.round(hax,3)," aX",np.round(aX,3),"angle %.1f"%np.degrees(np.arccos(np.clip(abs(hax@aX),-1,1))))
# now D(t) with new R and current parent R (up-based): need C_parent too
# parent arm R (up-based) from original formula: use frame from earlier code
src_arm=idx['LeftArm']; b_arm='Left Arm'; wqt_arm=np.array(sk[b_arm]['worldQuat'])
v_src_arm=pos[0,src]-pos[0,src_arm]; v_src_arm/=np.linalg.norm(v_src_arm); v_tgt_arm=np.array(sk['Left Elbow']['worldPos'])-np.array(sk[b_arm]['worldPos']); v_tgt_arm/=np.linalg.norm(v_tgt_arm)
up=np.array([0,1.,0]); Rarm=frame(v_src_arm,up)@frame(v_tgt_arm,up).T
Cp=qmul(qmul(qconj(rot[0,src_arm]),B.matrix_to_quat(Rarm)),wqt_arm)
rest_local_skel=r.rest_local[b]
print("rest_local_skel vs anim rest local:")
for t in (0,150,300,450):
    loc=B.qmul(B.qmul(qconj(Cp),lrot[t,src]),Cc)
    D=qmul(qconj(rest_local_skel),loc)
    ax=D[:3]/max(np.linalg.norm(D[:3]),1e-9)
    print("  t%3d D angle %.1f  |axis.aX| %.2f"%(t,np.degrees(2*np.arccos(np.clip(abs(D[3]),-1,1))),abs(ax@aX)))
