import sys, numpy as np
sys.path.insert(0, r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code")
from bvh2roxy_v3 import retarget_bvh_v3, NAMES, WQ_T, qmul, qconj, qrot
V=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack"
src=V+r"\Data\raw\100style\100STYLE\Neutral\Neutral_FW.bvh"
import os
print("exists",os.path.exists(src))
if os.path.exists(src):
    r=retarget_bvh_v3(src,"100STYLE",fps_out=30.0)
    wq=r["world_quat"].astype(float); T=r["frames"]
    for b in ("Left Foot","Right Foot"):
        d=qmul(wq[:,NAMES.index(b)], np.broadcast_to(qconj(WQ_T[b]),(T,4)))
        nrm=qrot(d,np.broadcast_to(np.array([0.,-1.,0.]),(T,3)))
        print(b,"sole up frac %.2f mean y %.2f"%( (nrm[:,1]>0).mean(), nrm[:,1].mean()))
    print("T",T)
