import sys, numpy as np
sys.path.insert(0, r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code")
import bvh2roxy_v2 as B
V=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack"
r=B.retarget_bvh_v2(V+r"\Data\raw\lafan1\lafan1\walk1_subject1.bvh","LAFAN1",max_frames=900,fps_out=30.0)
n=r["names"]; wq=r["world_quat"].astype(float); wp=r["world_pos"].astype(float)
for f in (0,450):
    i=n.index("Left Arm"); q=wq[f,i]
    print("f",f,"wq LeftArm",np.round(q,3))
    print("  wp Arm",np.round(wp[f,i],2),"wp Elbow",np.round(wp[f,i+1],2))
# rest world dir from skeleton
import json
sk=json.load(open(V+r"\Data\roxy_skeleton.json",encoding="utf-8"))
print("roxy rest pos Arm",np.round(sk["Left Arm"]["worldPos"],3),"Elbow",np.round(sk["Left Elbow"]["worldPos"],3))
print("rest world quat Arm",np.round(sk["Left Arm"]["worldQuat"],3))
# source rest dirs (frame0 mirrored)
m=B.parse_bvh(V+r"\Data\raw\lafan1\lafan1\walk1_subject1.bvh",max_frames=900); pos,rot,lrot=B.fk(m); idx={x:i for i,x in enumerate(m["joints"])}
pos=pos.copy(); pos[...,0]*=-1
print("src rest Arm pos",np.round(pos[0,idx["LeftArm"]],1),"ForeArm",np.round(pos[0,idx["LeftForeArm"]],1),"dir",np.round(pos[0,idx["LeftForeArm"]]-pos[0,idx["LeftArm"]],1))
print("src f450 dir",np.round(pos[450,idx["LeftForeArm"]]-pos[450,idx["LeftArm"]],1))
