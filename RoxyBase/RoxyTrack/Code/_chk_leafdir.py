import sys, numpy as np
sys.path.insert(0, r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code")
import bvh2roxy_v2 as B, bvh2roxy_v3 as B3
V=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack"
m=B.parse_bvh(r"D:\Mind\BandaiMocap\dataset\Bandai-Namco-Research-Motiondataset-1\data\dataset-1_walk_normal_001.bvh"); pos,rot,lrot=B.fk(m); idx={x:i for i,x in enumerate(m["joints"])}
pos[:,:,0]*=-1
def na(v): return v/np.linalg.norm(v)
for b,p in (("Head","Neck"),("Left Toe","Left Foot"),("Right Toe","Right Foot")):
    sv=na(pos[0,idx[b]]-pos[0,idx[p]]); tv=na(B3.WP_T[b]-B3.WP_T[p])
    print(b,"rest dir src",np.round(sv,2),"tgt",np.round(tv,2),"angle %.1f"%np.degrees(np.arccos(np.clip(np.dot(sv,tv),-1,1))))
