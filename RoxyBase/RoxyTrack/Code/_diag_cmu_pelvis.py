import sys, numpy as np
sys.path.insert(0, r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code")
import bvh2roxy_v2 as B, bvh2roxy_v3 as B3
V=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack"
m=B.parse_bvh(V+r"\Data\raw\cmu\data\002\02_01.bvh",max_frames=10); pos,rot,lrot=B.fk(m); idx={x:i for i,x in enumerate(m["joints"])}
print("CMU joints",m["joints"])
def angv(a,b): return np.degrees(np.arccos(np.clip(np.dot(a/np.linalg.norm(a),b/np.linalg.norm(b)),-1,1)))
d=np.load(V+r"\Code\CMU_02_01_walk_v3.npz",allow_pickle=True); wp=d["world_pos"].astype(float); wq=d["world_quat"].astype(float); n=[str(x) for x in d["names"]]
for f in (0,20,43,60,85):
    # source: hips->lowerback / lowerback->spine1 / hips->neck?
    s_up=(pos[f,idx["LowerBack"]]-pos[f,idx["Hips"]]); s_chest=(pos[f,idx["Spine1"]]-pos[f,idx["LowerBack"]]); 
    st=angv(s_up,np.array([0,1,0])); sct=angv(s_chest,np.array([0,1,0]))
    t_up=(wp[f,1]-wp[f,0]); t_chest=(wp[f,2]-wp[f,1])
    tt=angv(t_up,np.array([0,1,0])); tct=angv(t_chest,np.array([0,1,0]))
    print("f%d SRC hips->LB tilt %.1f  LB->Spine1 tilt %.1f | TGT hips->spine tilt %.1f  spine->chest %.1f"%(f,st,sct,tt,tct))
print("target up lengths:", np.round(np.linalg.norm(wp[:3,1]-wp[:3,0],axis=1),3), "src",np.round(np.linalg.norm(pos[:3,idx["LowerBack"]]-pos[:3,idx["Hips"]],axis=1),2))
