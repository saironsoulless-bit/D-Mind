import sys, numpy as np
sys.path.insert(0, r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code")
import bvh2roxy_v2 as B, bvh2roxy_v3 as B3
V=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack"
m=B.parse_bvh(V+r"\Data\raw\100style\100STYLE\Neutral\Neutral_FW.bvh"); pos,rot,lrot=B.fk(m); idx={x:i for i,x in enumerate(m["joints"])}
d=np.load(V+r"\Code\100STYLE_Neutral_FW_v3.npz",allow_pickle=True); wq=d["world_quat"].astype(float); wp=d["world_pos"].astype(float); n=[str(x) for x in d["names"]]
mp=B.MAP["100STYLE"]; par=B3.PARENTS
def ang(q):
    return np.degrees(2*np.arccos(np.clip(abs(q[3]) if q.ndim==1 else np.abs(q[:,3]),-1,1)))
f=1000
# source local delta from rest local (frame0)
for b in n:
    sb=idx[mp[b]]
    s_delta=B.qmul(lrot[f,sb],B.qconj(lrot[0,sb]))
    # target local: world per ns; local = inv(world parent)*world child, Hips local = inv(Armature)*world
    j=n.index(b); p=par[b]
    tq=wq[f,j]; tp=B3.WQ_T[b]
    # target local delta relative to rest: local(t)*inv(restlocal)
    li=np.linalg.inv(np.eye(1)) if False else None
    # use world-frame delta of bone relative to rest instead (comparable to source? no)
    print("%-14s src_local_delta_angle %.1f"%(b,ang(s_delta)), end='  ')
    print()
