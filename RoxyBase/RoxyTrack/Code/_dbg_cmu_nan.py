import sys, numpy as np
sys.path.insert(0, r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code")
import bvh2roxy_v2 as B, bvh2roxy_v3 as B3
p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\raw\cmu\data\002\02_01.bvh"
m=B.parse_bvh(p,max_frames=5); pos,rot,lrot=B.fk(m); idx={n:i for i,n in enumerate(m["joints"])}
for b in B3.NAMES:
    sb=idx[B3.MAP["CMU_MoCap"][b]]
    if b=="Hips": continue
    tc=B3.CHILD.get(b)
    if tc is None: continue
    vs=(pos[0,sb]-pos[0,sb]) if False else pos[0,idx[B3.MAP["CMU_MoCap"][tc]]]-pos[0,sb]
    n=np.linalg.norm(vs)
    if n<1e-6: print("ZERO vec",b,"->",tc,"pos",pos[0,sb])
print("rest positions:", {b:np.round(pos[0,idx[B3.MAP["CMU_MoCap"][b]]],1).tolist() for b in ["Foot" ] if False})
for b in ["Left Foot","Left Toe","Left leg","Left Knee","Head","Neck","Chest","Spine"]:
    sb=idx[B3.MAP["CMU_MoCap"][b]]; print(b,np.round(pos[0,sb],1))
