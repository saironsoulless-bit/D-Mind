import sys, numpy as np
sys.path.insert(0, r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code")
import bvh2roxy_v2 as B3
V=r"D:\Mind\BandaiMocap\dataset\Bandai-Namco-Research-Motiondataset-1\data\dataset-1_walk_normal_001.bvh"
m=B3.parse_bvh(V); pos,rot,lrot=B3.fk(m); idx={x:i for i,x in enumerate(m["joints"])}; T=m["n_frames"]
def ang(a):
    d=B3.qmul(a,np.broadcast_to(B3.qconj(a[0]),(len(a),4))); return np.degrees(2*np.arccos(np.clip(np.abs(d[:,3]),-1,1)))
aL=ang(lrot[:,idx["Toes_L"]]); aR=ang(lrot[:,idx["Toes_R"]])
# period via autocorr aL
for lag in range(10,120):
    c=np.corrcoef(aL[lag:],aL[:T-lag])[0,1]
    if lag in (20,25,30,35,40,45,50,55,60): print("auto lag",lag,round(c,2),end=' | ')
print()
# phase-symmetric test: compare aL[t] with aR[t+lag] and aL[t] with aR[t-lag]
best=[]
for lag in range(-70,71):
    if lag>=0: c=np.corrcoef(aL[lag:],aR[:T-lag])[0,1]
    else: c=np.corrcoef(aL[:lag],aR[-lag:])[0,1]
    best.append((c,lag))
print("best corr", max(best))
# geometry: toe fold = angle between foot dir (Foot->Toe) and toe's "rest direction" transformed?
# measure angle at toe joint: direction Foot->Toe vs direction of toe quat applied to rest vector
import json
sk=json.load(open(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\roxy_skeleton.json",encoding="utf-8"))
# use source: angle between (Toe - Foot) and (Foot - Knee) as crude? instead print pos
for b in ("LeftFoot","LeftToe","RightFoot","RightToe"):
    print(b,np.round(pos[0,idx[b]],1))
# 3D toe vector length and relative rotation angle between foot and toe (local quat angle from rest local)
for side,toe in (("Left","Toes_L"),("Right","Toes_R")):
    q=lrot[:,idx[toe]]; dd=B3.qmul(q,np.broadcast_to(B3.qconj(q[0]),(T,4)))
    print(side,"local toe angle mean/max",round(float(np.degrees(2*np.arccos(np.clip(np.abs(dd[:,3]),-1,1))).mean()),1),round(float(np.degrees(2*np.arccos(np.clip(np.abs(dd[:,3]),-1,1))).max()),1))
