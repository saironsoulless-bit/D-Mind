import sys, json, numpy as np
sys.path.insert(0, r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code")
import bvh2roxy_v2 as B
V=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack"
m=B.parse_bvh(V+r"\Data\raw\lafan1\lafan1\walk1_subject1.bvh",max_frames=900)
pos,rot,lrot=B.fk(m); idx={n:i for i,n in enumerate(m["joints"])}
pos=pos.copy(); pos[...,0]*=-1; rot=rot.copy(); rot[...,1]*=-1; rot[...,2]*=-1
wqt,wpost,restlt,arm=B.load_roxy()
b="Left Arm"; tip="Left Elbow"; mp=B.MAP["LAFAN1"]
rest_s=pos[0]
v_s=rest_s[idx[mp[tip]]]-rest_s[idx[mp[b]]]; v_t=wpost[tip]-wpost[b]
Fs=B.frame_from(v_s,np.array([0,1.,0])); Ft=B.frame_from(v_t,np.array([0,1.,0]))
R=B.rot_from_frames(Ft,Fs)
print("v_s",np.round(v_s/np.linalg.norm(v_s),2),"v_t",np.round(v_t/np.linalg.norm(v_t),2)); print("R=",np.round(R,2)); print("R@vs_norm",np.round(R@(v_s/np.linalg.norm(v_s)),2))
# direct test: target dir = R * D * R^T * v_t?
D=B.qmul(rot[450,idx[mp[b]]], B.qconj(rot[0,idx[mp[b]]]))
Rq=B.matrix_to_quat(R)
def apply(q,v):
    return B.qrot(q,v)
vt=v_t/np.linalg.norm(v_t)
print("D(vt) via RDR^T:", np.round(apply(B.qmul(B.qmul(Rq,D),B.qconj(Rq)), vt),2))
print("R(D(R^T vt)):", np.round(R@apply(D,R.T@vt),2))
print("R(D(v_s_norm)):", np.round(R@apply(D, v_s/np.linalg.norm(v_s)),2), " src actual f450 dir:", np.round((pos[450,idx[mp[tip]]]-pos[450,idx[mp[b]]])/np.linalg.norm(pos[450,idx[mp[tip]]]-pos[450,idx[mp[b]]]),2))
print("R @ actual src f450 dir:", np.round(R@((pos[450,idx[mp[tip]]]-pos[450,idx[mp[b]]])/np.linalg.norm(pos[450,idx[mp[tip]]]-pos[450,idx[mp[b]]])),2))
# what the code produced
r=B.retarget_bvh_v2(V+r"\Data\raw\lafan1\lafan1\walk1_subject1.bvh","LAFAN1",max_frames=900,fps_out=30.0)
i=r["names"].index("Left Arm")
print("code wq f450", np.round(r["world_quat"][450,i],3), "wq rest target", np.round(wqt[b],3))
# check what code dir gives
ld=B.qrot(B.qconj(wqt[b]), wpost[tip]-wpost[b]); print("localdir", np.round(ld,2), "-> world", np.round(B.qrot(r["world_quat"][450,i].astype(float), ld)/0.28,2))
