import sys, numpy as np
sys.path.insert(0, r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code")
import bvh2roxy_v2 as B, bvh2roxy_v3 as B3
V=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack"
d=np.load(V+r"\Code\Bandai_walk_normal_001_v3.npz",allow_pickle=True); n=[str(x) for x in d["names"]]; wq=d["world_quat"].astype(float); T=len(wq)
def ang(b):
    dd=B3.qmul(wq[:,n.index(b)], np.broadcast_to(B3.qconj(B3.WQ_T[b]),(T,4)))
    return np.degrees(2*np.arccos(np.clip(np.abs(dd[:,3]),-1,1)))
aL=ang("Left Toe"); aR=ang("Right Toe")
print("TGT Toe angle from rest: L max %.1f R max %.1f"%(aL.max(),aR.max()))
print("L:", np.round(aL[::10],0)); print("R:", np.round(aR[::10],0))
# cross-correlation
for lag in range(-60,61,5):
    if lag>=0: c=np.corrcoef(aL[lag:],aR[:T-lag])[0,1]
    else: c=np.corrcoef(aL[:lag],aR[-lag:])[0,1]
    print("lag %+d corr %.2f"%(lag,c), end=" | ")
print()
# SOURCE toes: use fk local/world rot
m=B.parse_bvh(V+r"\Data\raw\BandaiMocap\x" if False else r"D:\Mind\BandaiMocap\dataset\Bandai-Namco-Research-Motiondataset-1\data\dataset-1_walk_normal_001.bvh")
pos,rot,lrot=B.fk(m); idx={x:i for i,x in enumerate(m["joints"])}
for b in ("Toes_L","Toes_R"):
    q=rot[:,idx[b]]; q0=q[0]
    dd=B.qmul(q,np.broadcast_to(B.qconj(q0),(len(q),4)))
    a=np.degrees(2*np.arccos(np.clip(np.abs(dd[:,3]),-1,1)))
    print("SRC",b,"max %.1f"%a.max(), np.round(a[::10],0))
