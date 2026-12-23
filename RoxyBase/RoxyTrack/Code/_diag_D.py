import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from roxy_model import Roxy, NAMES, qmul, qconj
r=Roxy()
d=np.load(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v3\npz\LAFAN1\000000.npz',allow_pickle=True)
lq=np.asarray(d["local_quat"],dtype=float)
def ang(q): return np.degrees(2*np.arccos(np.clip(np.abs(q[3]),-1,1)))
for t in (0, 100, 2000):
    print("frame",t)
    for b in ("Left Knee","Left Elbow","Left Foot","Spine","Left Arm"):
        j=NAMES.index(b); D=qmul(qconj(r.rest_local[b]),lq[t,j])
        print("  %-12s angle(D)=%.1f deg   local vs rest angle=%.1f"%(b,ang(D),ang(qmul(qconj(r.rest_local[b]),lq[t,j]))))
# compare rest_local to WQ_T-based
sk=__import__("json").load(open(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\roxy_skeleton.json",encoding="utf-8"))
for b in ("Left Knee","Hips"):
    print(b,"model rest_local",np.round(r.rest_local[b],3),"skel",np.round(sk[b]["worldQuat"],3))
