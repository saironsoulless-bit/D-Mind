import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, json
import bvh2roxy_v2 as B
from roxy_model import Roxy
r=Roxy()
sk=json.load(open(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\roxy_skeleton.json",encoding="utf-8"))
m=B.parse_bvh(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\raw\lafan1\lafan1\walk1_subject1.bvh"); pos,rot,lrot=B.fk(m)
idx={n:i for i,n in enumerate(m['joints'])}; pos=pos.copy(); pos[...,0]*=-1; rot=rot.copy(); rot[...,1]*=-1; rot[...,2]*=-1
k0=75; mp=B.MAP["LAFAN1"]; T=900-k0
sc=idx[mp["Left Elbow"]]; sa=idx[mp["Left Arm"]]; f0=75
qsrc_rest_c=rot[0,sc]; qsrc_rest_a=rot[0,sa]
wqt_c=np.array(sk["Left Elbow"]["worldQuat"]); wqt_a=np.array(sk["Left Arm"]["worldQuat"])
def qm(a,b):
    ax,ay,az,aw=a[...,0],a[...,1],a[...,2],a[...,3]; bx,by,bz,bw=b[...,0],b[...,1],b[...,2],b[...,3]
    return np.stack([aw*bx+ax*bw+ay*bz-az*by, aw*by-ax*bz+ay*bw+az*bx, aw*bz+ax*by-ay*bx+az*bw, aw*bw-ax*bx-ay*by-az*bz],-1)
def qc(q): return np.stack([-q[...,0],-q[...,1],-q[...,2],q[...,3]],-1)
def frame(v,ref):
    v=v/np.linalg.norm(v); u=np.asarray(ref,float)-v*np.dot(ref,v); u/=np.linalg.norm(u); return np.stack([v,u,np.cross(v,u)],1)
def rx(a): return np.array([[1,0,0],[0,np.cos(a),-np.sin(a)],[0,np.sin(a),np.cos(a)]])
from bvh2roxy_v2 import matrix_to_quat as m2q
aX=np.array([x for x in r.joints if x['bone']=="Left Elbow"][0]['vec'])
# source hinge axis (local child frame)
d0=B.qmul(lrot[200,sc],B.qconj(lrot[0,sc])); axs=d0[:3]/np.linalg.norm(d0[:3])
A_s=B.qrot(rot[0,sc],axs); A_t=B.qrot(wqt_c,aX)
v_c_s=pos[0,idx[mp["Left Hand"]]]-pos[0,sc]; v_c_s/=np.linalg.norm(v_c_s)
v_c_t=np.array(sk["Left Hand"]["worldPos"])-np.array(sk["Left Elbow"]["worldPos"]); v_c_t/=np.linalg.norm(v_c_t)
v_a_s=pos[0,sc]-pos[0,sa]; v_a_s/=np.linalg.norm(v_a_s)
v_a_t=np.array(sk["Left Elbow"]["worldPos"])-np.array(sk["Left Arm"]["worldPos"]); v_a_t/=np.linalg.norm(v_a_t)
# source locals for frames (subsample 60)
fr=np.arange(f0,900,15)
ls_el=lrot[fr,sc]; ls_arm=lrot[fr,sa]
rest_local_el=r.rest_local["Left Elbow"]
# hinge-frame Fs/Ft for child (using axis) and arm (up)
Fs_c=np.stack([v_c_s,A_s,np.cross(v_c_s,A_s)],1); Ft_c=np.stack([v_c_t,A_t,np.cross(v_c_t,A_t)],1)
Fs_a=frame(v_a_s,np.array([0,1.,0])); Ft_a=frame(v_a_t,np.array([0,1.,0]))
best=None
for pc in range(0,360,3):
    Rc=Fs_c@(Ft_c@rx(np.deg2rad(pc))).T; Cc=qm(qm(qc(qsrc_rest_c),m2q(Rc)),wqt_c)
    for pa in range(0,360,6):
        Ra=Fs_a@(Ft_a@rx(np.deg2rad(pa))).T; Ca=qm(qm(qc(qsrc_rest_a),m2q(Ra)),wqt_a)
        D=qm(qm(qm(qc(rest_local_el),qc(Ca)),ls_el),Cc)
        # projection onto aX: angle between D and rotation about aX
        # residual rotation-angle error of best hinge approx:
        axD=D[:,:3]; wD=D[:,3]
        theta=2*np.arctan2(axD@aX,wD)
        # residual: angle between D and R_aX(theta)
        # cos(err/2)=|wD*cos(t/2)+(axD.aX)*sin(t/2)|
        c=np.abs(wD*np.cos(theta/2)+(axD@aX)*np.sin(theta/2)); c=np.clip(c,-1,1)
        err=np.degrees(2*np.arccos(c)).mean()
        if best is None or err<best[0]: best=(err,pc,pa)
print("best 2dof: mean projection err %.2f deg at roll_child %d roll_arm %d"%best)
