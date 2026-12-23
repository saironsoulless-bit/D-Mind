import sys, numpy as np
sys.path.insert(0, r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code")
import bvh2roxy_v2 as B
m=B.parse_bvh(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\raw\lafan1\lafan1\walk1_subject1.bvh",max_frames=200)
pos,rot,lrot=B.fk(m); idx={n:i for i,n in enumerate(m["joints"])}
for f in range(55,100,3):
    a=pos[f,idx["LeftForeArm"]]-pos[f,idx["LeftArm"]]; a/=np.linalg.norm(a)
    b=pos[f,idx["RightForeArm"]]-pos[f,idx["RightArm"]]; b/=np.linalg.norm(b)
    print(f, np.round(a,2), np.round(b,2))
