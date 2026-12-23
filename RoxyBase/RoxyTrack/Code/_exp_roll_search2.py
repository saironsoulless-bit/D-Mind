import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, json
import bvh2roxy_v2 as B
from roxy_model import Roxy
r=Roxy(); sk=json.load(open(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\roxy_skeleton.json",encoding="utf-8"))
m=B.parse_bvh(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\raw\lafan1\lafan1\walk1_subject1.bvh",max_frames=900)
pos,rot,lrot=B.fk(m); idx={n:i for i,n in enumerate(m['joints'])}
pos=pos.copy(); pos[...,0]*=-1; rot=rot.copy(); rot[...,1]*=-1; rot[...,2]*=-1
mp=B.MAP["LAFAN1"]; print("parent map",mp.get("Left Arm"),mp.get("Left leg"))
from numpy import dot
def qm(a,b):
    ax,ay,az,aw=a; bx,by,bz,bw=b
    return np.array([aw*bx+ax*bw+ay*bz-az*by, aw*by-ax*bz+ay*bw+az*bx, aw*bz+ax*by-ay*bx+az*bw, aw*bw-ax*bx-ay*by-az*bz])
def qc(q): return np.array([-q[0],-q[1],-q[2],q[3]])
def qrot(q,v):
    x,y,z,w=q; vx,vy,vz=v
    ix=w*vx+y*vz-z*vy; iy=w*vy+z*vx-x*vz; iz=w*vz+x*vy-y*vx; iw=-x*vx-y*vy-z*vz
    return np.array([ix*w+iw*-x+iy*-z-iz*-y, iy*w+iw*-y+iz*-x-ix*-z, iz*w+iw*-z+ix*-y-iy*-x])
def frame(v,ref):
    v=v/np.linalg.norm(v); u=np.asarray(ref,float)-v*np.dot(ref,v); u/=np.linalg.norm(u); return np.stack([v,u,np.cross(v,u)],1)
def rx(a): return np.array([[1,0,0],[0,np.cos(a),-np.sin(a)],[0,np.sin(a),np.cos(a)]])
from bvh2roxy_v2 import matrix_to_quat as m2q
NAMES=["Hips","Spine","Chest","Neck","Head","Left Shoulder","Left Arm","Left Elbow","Left Hand","Right Shoulder","Right Arm","Right Elbow","Right Hand","Left leg","Left Knee","Left Foot","Left Toe","Right leg","Right Knee","Right Foot","Right Toe"]
for bone,child,parent in (("Left Elbow","Left Hand","Left Arm"),("Left Knee","Left Foot","Left leg")):
    sc=idx[mp[bone]]; sp=idx[mp[parent]]
    aX=np.array([x for x in r.joints if x['bone']==bone][0]['vec'])
    d0=B.qmul(lrot[200,sc],B.qconj(lrot[0,sc])); axs=d0[:3]/np.linalg.norm(d0[:3])
    A_s=qrot(rot[0,sc],axs); A_t=qrot(np.array(sk[bone]["worldQuat"]),aX)
    vs_v=pos[0,idx[mp[child]]]-pos[0,idx[mp[bone]]]; vs_v/=np.linalg.norm(vs_v)
    vt_v=np.array(sk[child]["worldPos"])-np.array(sk[bone]["worldPos"]); vt_v/=np.linalg.norm(vt_v)
    vp_s=pos[0,sc]-pos[0,sp]; vp_s/=np.linalg.norm(vp_s); vp_t=np.array(sk[bone]["worldPos"])-np.array(sk[parent]["worldPos"]); vp_t/=np.linalg.norm(vp_t)
    best=None
    for sgn in (1.,-1.):
        Fs=np.stack([vs_v,sgn*A_s,np.cross(vs_v,sgn*A_s)],1); Ft=np.stack([vt_v,A_t,np.cross(vt_v,A_t)],1)
        Rc=Fs@Ft.T; Cc=qm(qm(qc(rot[0,sc]),m2q(Rc)),np.array(sk[bone]["worldQuat"]))
        Fsq=frame(vp_s,np.array([0,1.,0])); Ftq=frame(vp_t,np.array([0,1.,0]))
        for psi in np.deg2rad(np.arange(0,360,1.0)):
            Rp=Fsq@(Ftq@rx(psi)).T; Cp=qm(qm(qc(rot[0,sp]),m2q(Rp)),np.array(sk[parent]["worldQuat"]))
            K=qm(qm(qm(qc(r.rest_local[bone]),qc(Cp)),lrot[0,sc]),Cc)
            ax=K[:3]/max(np.linalg.norm(K[:3]),1e-12); e=np.degrees(np.arccos(np.clip(abs(ax@aX),-1,1)))
            if best is None or e<best[0]: best=(e,np.degrees(psi),sgn,np.degrees(2*np.arccos(np.clip(abs(K[3]),-1,1))))
    print("%-11s best K-axis err %.1f deg at psi %.0f (sgn %+.0f), K angle %.1f"%(bone,best[0],best[1],best[2],best[3]))
