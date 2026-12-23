import sys, numpy as np
sys.path.insert(0, r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code")
import bvh2roxy_v2 as B
m=B.parse_bvh(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\raw\lafan1\lafan1\walk1_subject1.bvh",max_frames=900)
pos,rot,lrot=B.fk(m); idx={n:i for i,n in enumerate(m["joints"])}
for f in (0,30,60,90,120,150,200,450,700,850,899):
    la=pos[f,idx["LeftForeArm"]]-pos[f,idx["LeftArm"]]; la/=np.linalg.norm(la)
    lh=np.array([pos[f,idx["LeftHand"]][0],pos[f,idx["LeftHand"]][1],pos[f,idx["LeftHand"]][2]]); hy=pos[f,idx["Hips"]][1]
    print("f%3d Larm %s handY-HipsY %.1f"%(f,np.round(la,2),lh[1]-hy))
