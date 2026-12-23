import sys, numpy as np
sys.path.insert(0, r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code")
import bvh2roxy_v3 as B3
V=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code"
d=np.load(V+r"\walk1_v3.npz",allow_pickle=True); n=[str(x) for x in d["names"]]; wp=d["world_pos"].astype(float); wq=d["world_quat"].astype(float); T=len(wp)
print("T",T,"hips y range %.2f..%.2f"%(wp[:,0,1].min(),wp[:,0,1].max()))
def ang_between(a,b):
    a=a/np.linalg.norm(a); b=b/np.linalg.norm(b); return np.degrees(np.arccos(np.clip(np.dot(a,b),-1,1)))
for f in (0,407,813):
    # knee bend: thigh dir vs shin dir
    for side in ("Left","Right"):
        th=wp[f,n.index(side+" Knee")]-wp[f,n.index(side+" leg")]; sh=wp[f,n.index(side+" Foot")]-wp[f,n.index(side+" Knee")]
        print("f%d %s knee bend %.0f deg  hipY %.2f"%(f,side,ang_between(th,sh),wp[f,0,1]))
    up=wp[f,4]-wp[f,0]; print("  torso tilt %.1f"%np.degrees(np.arccos(np.clip(up[1]/np.linalg.norm(up),-1,1))))
# source compare
m=B3.parse_bvh(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\raw\lafan1\lafan1\walk1_subject1.bvh",max_frames=200); pos,rot,lrot=B3.fk(m); idx={x:i for i,x in enumerate(m["joints"])}
for f in (0,25,50,85,90,95,100):
    th=pos[f,idx["LeftLeg"]]-pos[f,idx["LeftUpLeg"]]; sh=pos[f,idx["LeftFoot"]]-pos[f,idx["LeftLeg"]]
    print("SRC f%d hipY %.1f L knee bend %.0f"%(f,pos[f,idx["Hips"]][1],ang_between(th,sh)))
