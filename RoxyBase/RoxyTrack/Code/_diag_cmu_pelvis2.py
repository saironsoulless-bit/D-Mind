import sys, numpy as np
sys.path.insert(0, r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code")
import bvh2roxy_v2 as B, bvh2roxy_v3 as B3
V=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack"
m=B.parse_bvh(V+r"\Data\raw\cmu\data\002\02_01.bvh"); pos,rot,lrot=B.fk(m); idx={x:i for i,x in enumerate(m["joints"])}
def angv(a,b):
    n=np.linalg.norm(a,axis=-1,keepdims=True); return np.degrees(np.arccos(np.clip(np.sum(a*b,axis=-1)/np.maximum(n[:,0]*np.linalg.norm(b),1e-9),-1,1)))
d=np.load(V+r"\Code\CMU_02_01_walk_v3.npz",allow_pickle=True); wp=d["world_pos"].astype(float); n=[str(x) for x in d["names"]]
up=np.array([0,1.,0])
for f in (0,20,43,60,85):
    s_up=(pos[f,idx["LowerBack"]]-pos[f,idx["Hips"]]); s_ch=(pos[f,idx["Spine1"]]-pos[f,idx["LowerBack"]])
    t_up=(wp[f,1]-wp[f,0]); t_ch=(wp[f,2]-wp[f,1])
    def tilt(v): return np.degrees(np.arccos(np.clip(v[1]/np.linalg.norm(v),-1,1)))
    print("f%d SRC hips->LB %.1f LB->Spine1 %.1f | TGT hips->spine %.1f spine->chest %.1f | hipY src %.1f tgt %.2f"%(f,tilt(s_up),tilt(s_ch),tilt(t_up),tilt(t_ch),pos[f,idx["Hips"]][1],wp[f,0,1]))
print("target segment lens", np.round(np.linalg.norm(wp[0,1]-wp[0,0]),3), np.round(np.linalg.norm(wp[0,2]-wp[0,1]),3))
