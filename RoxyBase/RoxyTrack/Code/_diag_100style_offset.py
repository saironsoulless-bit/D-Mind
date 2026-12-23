import sys, numpy as np
sys.path.insert(0, r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code")
import bvh2roxy_v2 as B, bvh2roxy_v3 as B3
V=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack"
m=B.parse_bvh(V+r"\Data\raw\100style\100STYLE\Neutral\Neutral_FW.bvh"); pos,rot,lrot=B.fk(m); idx={x:i for i,x in enumerate(m["joints"])}; T=m["n_frames"]
mp=B.MAP["100STYLE"]
def elev(f):
    a=pos[f,idx[mp["Left Elbow"]]]-pos[f,idx[mp["Left Arm"]]]; b=pos[f,idx[mp["Right Elbow"]]]-pos[f,idx[mp["Right Arm"]]]
    return np.degrees(np.arcsin(np.clip(-0.5*(a[1]/np.linalg.norm(a)+b[1]/np.linalg.norm(b)),-1,1)))
print("source T",T,"elev[:20]",np.round([elev(i) for i in range(20)],0))
k0=0
while k0<T and abs(elev(k0))<20: k0+=1
print("trim k0",k0, "target frames", len(np.load(V+r"\Code\100STYLE_Neutral_FW_v3.npz",allow_pickle=True)["world_pos"]))
# now compare directions at target f1000 vs source f=k0+1000
d=np.load(V+r"\Code\100STYLE_Neutral_FW_v3.npz",allow_pickle=True); wp=d["world_pos"].astype(float); wq=d["world_quat"].astype(float)
posm=pos.copy(); posm[:,:,0]*=-1
def na(v): return v/np.linalg.norm(v)
for ft in (0,1000,1974,3000):
    fs=ft+k0
    ss=posm[fs,idx["LeftShoulder"]]-posm[fs,idx["RightShoulder"]]; ts=wp[ft,5]-wp[ft,9]
    print("f%d shoulder line src %s tgt %s | ang src %.0f tgt %.0f"%(ft,np.round(na(ss),2),np.round(na(ts),2), np.degrees(np.arccos(np.clip(np.dot(na(ss),na(ts)),-1,1))), 0))
    la=posm[fs,idx["LeftElbow"]]-posm[fs,idx["LeftShoulder"]]; ta=wp[ft,6]-wp[ft,5]
    print("   Larm src %s tgt %s"%(np.round(na(la),2),np.round(na(ta),2)))
