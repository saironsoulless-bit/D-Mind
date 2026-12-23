import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, json
from roxy_model import Roxy, NAMES, qmul, qconj, q_to_mat
r=Roxy()
def mat_to_q(R):
    # accept batched 3x3
    from roxy_model import mat_to_q as m2q
    return m2q(R)
# baseline metrics on walk1_v3: per-hinge projection error (orientation of elbow bone, direction child)
d=np.load("walk1_v3.npz",allow_pickle=True); lq=np.asarray(d['local_quat'],float); wq=np.asarray(d['world_quat'],float); wp=np.asarray(d['world_pos'],float)
A=r.angles_from_local(lq)
T=len(lq)
b="Left Elbow"; j=NAMES.index(b); jd=[x for x in r.joints if x['bone']==b]; aX=np.array(jd[0]['vec'])
# reconstruct elbow local orientation from A (model FK): rest_local * Rx(theta) (axis model = -aX? builder flipped X)
# easier: compute from A: D_model = Rx_axis(theta) with figure of rotation about original aX by theta (since model axis=-aX and angle=theta => rotation about aX by -theta)
def rotq(a,th): return np.r_[a*np.sin(th/2),np.cos(th/2)]
errs=[];dirs=[]
wqe=np.array(json.load(open(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\roxy_skeleton.json",encoding="utf-8"))[b]["worldQuat"])
d0=np.array(json.load(open(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\roxy_skeleton.json",encoding="utf-8"))["Left Hand"]["worldPos"])-np.array(json.load(open(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\roxy_skeleton.json",encoding="utf-8"))[b]["worldPos"]); d0/=np.linalg.norm(d0)
for t in range(0,T,20):
    D=qmul(qconj(r.rest_local[b]),lq[t,j]); ax=D[:3]/max(np.linalg.norm(D[:3]),1e-9)
    th=A[t,r.joints.index(jd[0])]  # angle about aX by -th
    Dm=rotq(aX,-th)
    e=np.degrees(2*np.arccos(np.clip(abs(np.sum(D*Dm)),0,1))); errs.append(e)
print("baseline walk1: elbow orientation err mean %.1f max %.1f"%(np.mean(errs),np.max(errs)))
