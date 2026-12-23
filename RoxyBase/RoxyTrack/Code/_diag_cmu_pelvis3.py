import sys, numpy as np
sys.path.insert(0, r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code")
import bvh2roxy_v2 as B, bvh2roxy_v3 as B3
V=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack"
m=B.parse_bvh(V+r"\Data\raw\cmu\data\002\02_01.bvh"); pos,rot,lrot=B.fk(m); idx={x:i for i,x in enumerate(m["joints"])}
d=np.load(V+r"\Code\CMU_02_01_walk_v3.npz",allow_pickle=True); wq=d["world_quat"].astype(float); wp=d["world_pos"].astype(float); n=[str(x) for x in d["names"]]
def tilt(v): return np.degrees(np.arccos(np.clip(v[1]/np.linalg.norm(v),-1,1)))
for f in (0,20,43,60,85):
    # source hips up: hips->Spine1
    sv=pos[f,idx["Spine1"]]-pos[f,idx["Hips"]]
    # target hips up: rotate rest hips->chest by delta q = wq*conj(rest)
    delta=B3.qmul(wq[f,0],B3.qconj(B3.WQ_T["Hips"]))
    tv=B3.qrot(delta, B3.WP_T["Chest"]-B3.WP_T["Hips"])
    print("f%d hips-up tilt: src %.1f  tgt %.1f  | src vec %s tgt %s"%(f,tilt(sv),tilt(tv),np.round(sv/np.linalg.norm(sv),2),np.round(tv/np.linalg.norm(tv),2)))
# head tilt earlier
for f in (0,43,85):
    print("head-up tilt tgt %.1f"%tilt(wp[f,4]-wp[f,0]), "src", round(tilt(pos[f,idx["Head"]]-pos[f,idx["Hips"]]),1))
