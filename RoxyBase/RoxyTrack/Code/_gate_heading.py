import sys, numpy as np
sys.path.insert(0, r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code")
import bvh2roxy_v3 as B3
V=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code"
files=["walk1_v3","CMU_02_01_walk_v3","CMU_02_03_run_v3","LAFAN1_run1_subject2_v3","Bandai_walk_normal_001_v3","SOMA_jump_and_land_heavy_001_v3"]
def heading_delta(wq_b):
    d=B3.qmul(wq_b, np.broadcast_to(B3.qconj(wq_b[0]),(len(wq_b),4)))
    f=B3.qrot(d, np.broadcast_to(np.array([0.,0.,1.]),(len(wq_b),3)))
    h=np.degrees(np.unwrap(np.arctan2(f[:,0], f[:,2])))
    return h
for fn in files:
    d=np.load(V+"\\"+fn+".npz",allow_pickle=True); wq=d["world_quat"].astype(float); n=[str(x) for x in d["names"]]; T=len(wq)
    hh=heading_delta(wq[:,0]); hf=heading_delta(wq[:,n.index("Left Foot")]); hr=heading_delta(wq[:,n.index("Right Foot")])
    print("%s: Hips f0 %.0f mid %.0f end %.0f | LFoot mid %.0f end %.0f | diff end %.0f | maxdiff %.0f"%(fn,hh[0],hh[T//2],hh[-1],hf[T//2],hf[-1],abs(hf[-1]-hh[-1]),np.max(np.abs(hf-hh))))
