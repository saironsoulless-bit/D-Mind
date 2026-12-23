import sys, numpy as np
sys.path.insert(0, r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code")
import bvh2roxy_v2 as B
V=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack"
m=B.parse_bvh(V+r"\Data\raw\100style\100STYLE\Neutral\Neutral_FW.bvh"); pos,rot,lrot=B.fk(m); idx={x:i for i,x in enumerate(m["joints"])}
pos[:,:,0]*=-1
d=np.load(V+r"\Code\100STYLE_Neutral_FW_v3.npz",allow_pickle=True); wp=d["world_pos"].astype(float); T=len(wp)
def ang(a,b): return np.degrees(np.arccos(np.clip(np.dot(a,b)/np.linalg.norm(a)/np.linalg.norm(b),-1,1)))
for f in (0,100,500,1000,1974,3000,3900):
    s_sh=pos[f,idx["LeftShoulder"]]-pos[f,idx["RightShoulder"]]; s_hip=pos[f,idx["LeftHip"]]-pos[f,idx["RightHip"]]
    t_sh=wp[f,5]-wp[f,9]; t_hip=wp[f,13]-wp[f,17]
    print("f%d src shoulder-vs-hip %.0f  tgt %.0f | src headY %.0f tgt %.0f"%(f,ang(s_sh,s_hip),ang(t_sh,t_hip),pos[f,idx["Head"]][1],wp[f,4,1]))
