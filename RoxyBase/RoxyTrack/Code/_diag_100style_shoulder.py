import sys, numpy as np
sys.path.insert(0, r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code")
import bvh2roxy_v2 as B, bvh2roxy_v3 as B3
V=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack"
p=V+r"\Data\raw\100style\100STYLE\Neutral\Neutral_FW.bvh"
m=B.parse_bvh(p); pos,rot,lrot=B.fk(m); idx={x:i for i,x in enumerate(m["joints"])}
mv=pos.copy(); mv[:,:,0]*=-1
d=np.load(V+r"\Code\100STYLE_Neutral_FW_v3.npz",allow_pickle=True); wp=d["world_pos"].astype(float); T=len(wp); n=[str(x) for x in d["names"]]
def na(v): return v/np.linalg.norm(v)
for f in (0,500,1974,3000):
    ss=mv[f,idx["LeftShoulder"]]-mv[f,idx["RightShoulder"]]; ts=wp[f,5]-wp[f,9]
    print("f%d shoulder line src %s tgt %s  | torso fwd? src Chest4 %s tgt %s"%(f,np.round(na(ss),2),np.round(na(ts),2),np.round(na(mv[f,idx["Chest4"]]-mv[f,idx["Hips"]]),2),np.round(na(wp[f,2]-wp[f,0]),2)))
# arm directions
for f in (0,500,1974):
    la=mv[f,idx["LeftElbow"]]-mv[f,idx["LeftShoulder"]]; ta=wp[f,6]-wp[f,5]
    ra=mv[f,idx["RightElbow"]]-mv[f,idx["RightShoulder"]]; tra=wp[f,10]-wp[f,9]
    print("f%d Larm src %s tgt %s | Rarm src %s tgt %s"%(f,np.round(na(la),2),np.round(na(ta),2),np.round(na(ra),2),np.round(na(tra),2)))
