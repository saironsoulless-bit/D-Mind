import sys, numpy as np
sys.path.insert(0, r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code")
import bvh2roxy_v2 as B, bvh2roxy_v3 as B3
V=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack"
m=B.parse_bvh(r"D:\Mind\BandaiMocap\dataset\Bandai-Namco-Research-Motiondataset-1\data\dataset-1_walk_normal_001.bvh"); pos,rot,lrot=B.fk(m); idx={x:i for i,x in enumerate(m["joints"])}
pos[:,:,0]*=-1
d=np.load(V+r"\Code\Bandai_walk_normal_001_v3.npz",allow_pickle=True); wp=d["world_pos"].astype(float); n=[str(x) for x in d["names"]]
def direrr(f,si,ti):
    s=pos[f,idx[si]]-pos[f,idx[si]]*0   # placeholder
for f in (0,97,150):
    sv=pos[f,idx["Head"]]-pos[f,idx["Neck"]]; tv=wp[f,4]-wp[f,3]
    sv2=pos[f,idx["Hand_L"]]-pos[f,idx["LowerArm_L"]]; tv2=wp[f,8]-wp[f,7]
    def nrm(v): return v/np.linalg.norm(v)
    print("f%d Head dir src %s tgt %s | LHand dir src %s tgt %s"%(f,np.round(nrm(sv),2),np.round(nrm(tv),2),np.round(nrm(sv2),2),np.round(nrm(tv2),2)))
