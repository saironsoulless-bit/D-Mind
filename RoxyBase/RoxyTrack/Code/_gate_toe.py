import sys, numpy as np
sys.path.insert(0, r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code")
import bvh2roxy_v3 as B3
V=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code"
d=np.load(V+r"\Bandai_walk_normal_001_v3.npz",allow_pickle=True); n=[str(x) for x in d["names"]]; wq=d["world_quat"].astype(float); T=len(wq)
# Toe angle from rest: angle(wq_t * inv(rest_wq_t))
for b in ("Left Toe","Right Toe"):
    q0=B3.WQ_T[b]; dd=B3.qmul(wq[:,n.index(b)], np.broadcast_to(B3.qconj(q0),(T,4)))
    ang=np.degrees(2*np.arccos(np.clip(np.abs(dd[:,3]),-1,1)))
    print(b,"mean %.1f max %.1f"%(ang.mean(),ang.max()))
