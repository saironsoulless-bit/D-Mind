import sys, numpy as np
sys.path.insert(0, r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code")
import bvh2roxy_v2 as B
m=B.parse_bvh(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\raw\lafan1\lafan1\walk1_subject1.bvh",max_frames=900)
pos,rot,lrot=B.fk(m); idx={n:i for i,n in enumerate(m["joints"])}
for f in (0,450,899):
    la=pos[f,idx["LeftForeArm"]]-pos[f,idx["LeftArm"]]; ra=pos[f,idx["RightForeArm"]]-pos[f,idx["RightArm"]]
    ll=pos[f,idx["LeftLeg"]]-pos[f,idx["LeftUpLeg"]]; rl=pos[f,idx["RightLeg"]]-pos[f,idx["RightUpLeg"]]
    print("SRC f%d Larm %s Rarm %s Lleg %s Rleg %s"%(f,np.round(la/np.linalg.norm(la),2),np.round(ra/np.linalg.norm(ra),2),np.round(ll/np.linalg.norm(ll),2),np.round(rl/np.linalg.norm(rl),2)))
d=np.load(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\walk1_v2.npz",allow_pickle=True); n=[str(x) for x in d["names"]]; wp=d["world_pos"].astype(float)
for f in (0,450,899):
    la=wp[f,n.index("Left Elbow")]-wp[f,n.index("Left Arm")]; ll=wp[f,n.index("Left Knee")]-wp[f,n.index("Left leg")]
    print("TGT f%d Larm %s Lleg %s LSh %s RSh %s"%(f,np.round(la/np.linalg.norm(la),2),np.round(ll/np.linalg.norm(ll),2),np.round(wp[f,5],2),np.round(wp[f,9],2)))
import json
sk=json.load(open(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\roxy_skeleton.json",encoding="utf-8"))
for b in ("Hips","Spine","Left Arm","Left Elbow","Left leg","Left Knee"):
    print("roxy rest",b,np.round(sk[b]["worldPos"],2))
