import sys, json, numpy as np
sys.path.insert(0, r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code")
import bvh2roxy_v2 as B
V=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack"
m=B.parse_bvh(V+r"\Data\raw\lafan1\lafan1\walk1_subject1.bvh",max_frames=900)
pos,rot,lrot=B.fk(m); idx={n:i for i,n in enumerate(m["joints"])}
rot=rot.copy(); rot[...,1]*=-1; rot[...,2]*=-1
sk=json.load(open(V+r"\Data\roxy_skeleton.json",encoding="utf-8"))
wqt={n:np.array(sk[n]["worldQuat"],float) for n in B.NAMES}
rest_s=pos[0].copy(); rest_s[:,0]*=-1
qmul=B.qmul; qconj=B.qconj; qrot=B.qrot
def dir_from_wq(q, jn, child):
    # target bone direction: local child offset in bone local frame -> world
    # rest: world dir d_rest; localdir = inv(rest_wq)*d_rest ; then world = q * localdir
    d_rest=wqt[child]  # position
    return None
# build rest local directions: local child offset = inv(rest_wq_b)*(pos_rest_child - pos_rest_b)
def tgt_dir(q_world, b, parent_world=None):
    p_rest=np.array(sk[b]["worldPos"]); c_rest=np.array(sk[CH[b]]["worldPos"])
    local=qrot(qconj(wqt[b]), c_rest-p_rest)
    return qrot(q_world, local)
CH={}
for b in B.NAMES:
    for cand in B.NAMES:
        if B.PARENTS.get(cand)==b: CH[b]=cand; break
bones=["Left Arm","Left ForeArm","Left Shoulder","Left leg","Left UpLeg","Spine"]
for b in ["Left Arm","Left leg","Left ForeArm","Left leg"]:
    pass
b="Left Arm"; ch="Left Elbow"
sb="LeftArm"; sch="LeftForeArm"
D=B.qmul(rot[:,idx[sb]], qconj(rot[0,idx[sb]]))
A=B.qmul(wqt[b], qconj(rot[0,idx[sb]]))
for f in (0,450):
    # candidate A: q_t(t)=q_t_rest*inv(q_s_rest)*q_s(t) = A*rot(t)
    qa=qmul(A, rot[f,idx[sb]])
    # dir: A maps local? use formula: target world orientation qa; direction of child = qa * localdir where localdir from rest
    ld=qrot(qconj(wqt[b]), np.array(sk[ch]["worldPos"])-np.array(sk[b]["worldPos"]))
    da=qrot(qa,ld)
    # candidate B current impl: R D R^T q_rest = R*rot(t)*R^T*q_rest... but R unknown here; approximate via q_rest*inv(q_s_rest)*rot(t)? that's A. skip
    ds=None
    print("A f%d dir=%s"%(f,np.round(da/np.linalg.norm(da),2)))
print("target rest dir for Arm:", np.round(qrot(wqt[b], qrot(qconj(wqt[b]), np.array(sk[ch]["worldPos"])-np.array(sk[b]["worldPos"])))/0.28,2))
print("src rest dir", np.round((rest_s[idx[sch]]-rest_s[idx[sb]])/np.linalg.norm(rest_s[idx[sch]]-rest_s[idx[sb]]),2),"src f450 dir",np.round((pos[450,idx[sch]]-pos[450,idx[sb]])/np.linalg.norm(pos[450,idx[sch]]-pos[450,idx[sb]]),2))
