import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
import bvh2roxy_v2 as B
import bvh2roxy_v3 as V3
from roxy_model import Roxy, qmul, qconj
r=Roxy()
m=B.parse_bvh(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\raw\lafan1\lafan1\walk1_subject1.bvh",max_frames=900)
pos,rot,lrot=B.fk(m); idx={n:i for i,n in enumerate(m['joints'])}
pos=pos.copy(); pos[...,0]*=-1; rot=rot.copy(); rot[...,1]*=-1; rot[...,2]*=-1
k0=75
pos=pos[k0:]; rot=rot[k0:]; lrot=lrot[k0:]
rest_s=pos[0].copy()
mp=B.MAP["LAFAN1"]
fwd_s=V3._fwd if hasattr(V3,'_fwd') else None
# recompute R for arm and elbow with same code path as converter (no fwd available -> replicate)
def frame(v,ref):
    return V3.frame(v,ref)
# C_b = conj(qsrc_rest)*R_b*wq_t_rest
def Cq(b):
    R=V3.rot_rest(b, rest_s, idx, mp)
    return qmul(qmul(qconj(rot[0,idx[mp[b]]]), V3.mat2quat(R)), V3.WQ_T[b]), R
Cp,Rp=Cq("Left Arm"); Cc,Rc=Cq("Left Elbow")
print("R_arm axis check:", np.round(np.linalg.det(Rp),3), "R_elbow det", np.round(np.linalg.det(Rc),3))
# local_src for elbow
p=idx[mp["Left Arm"]]; c=idx[mp["Left Elbow"]]
ls=lrot[:,c]  # BVH local rotation
h0=qconj(ls[0])
for t in (20,50,100,200):
    lsr=qmul(qconj(lrot[0,c]),ls[t])            # hinge delta in source child frame
    lt=qmul(qmul(qconj(Cp),ls[t]),Cc)           # local_tgt
    D=qmul(qconj(r.rest_local["Left Elbow"]),lt)
    pred=qmul(qmul(qconj(r.rest_local["Left Elbow"]), qmul(qconj(Cp), qmul(ls[0], Cc))),
              qmul(qmul(qconj(Cc), lsr), Cc))
    e=np.degrees(2*np.arccos(np.clip(abs(np.dot(D,pred)),0,1)))
    axis=lsr[:3]/max(np.linalg.norm(lsr[:3]),1e-9)
    print("t%3d identity err %.3f deg | source hinge axis %s ang %.1f"%(t,e,np.round(axis,2),np.degrees(2*np.arccos(np.clip(abs(lsr[3]),-1,1)))))
