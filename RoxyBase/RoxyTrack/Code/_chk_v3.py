import sys, numpy as np
sys.path.insert(0, r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code")
import bvh2roxy_v3 as B3
V=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code"
r=B3.retarget_bvh_v3(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\raw\lafan1\lafan1\walk1_subject1.bvh","LAFAN1",max_frames=900,fps_out=30.0)
n=r["names"]; wq=r["world_quat"].astype(float); wp=r["world_pos"].astype(float); T=r["frames"]
np.savez_compressed(V+r"\walk1_v3.npz", names=np.array(n), local_quat=r["local_quat"], world_quat=r["world_quat"].astype(np.float32), world_pos=r["world_pos"], root_pos=r["root_pos"])
for f in (0,450,899):
    i=n.index("Left Arm"); ld=B3.qrot(B3.qconj(B3.WQ_T["Left Arm"]), B3.WP_T["Left Elbow"]-B3.WP_T["Left Arm"]); dv=B3.qrot(wq[f,i],ld); dv/=np.linalg.norm(dv)
    il=n.index("Left leg"); ld2=B3.qrot(B3.qconj(B3.WQ_T["Left leg"]), B3.WP_T["Left Knee"]-B3.WP_T["Left leg"]); dv2=B3.qrot(wq[f,il],ld2); dv2/=np.linalg.norm(dv2)
    up=wp[f,4]-wp[f,0]; tilt=np.degrees(np.arccos(np.clip(up[1]/np.linalg.norm(up),-1,1)))
    print("f%d LeftArm dir %s LeftLeg dir %s tilt %.1f deg  Hips %s Head %s LHand %s RHand %s"%(f,np.round(dv,2),np.round(dv2,2),tilt,np.round(wp[f,0],2),np.round(wp[f,4],2),np.round(wp[f,8],2),np.round(wp[f,12],2)))
# sole normals
for b in ("Left Foot","Right Foot"):
    rw=B3.WQ_T[b]
    delta=B3.qmul(wq[:,n.index(b)],np.broadcast_to(B3.qconj(rw),(T,4)))
    nrm=B3.qrot(delta,np.broadcast_to(np.array([0.,-1.,0.]),(T,3)))
    print(b,"sole normal y mean %.2f frac up %.2f"%(nrm[:,1].mean(),(nrm[:,1]>0).mean()))
print("feet y min %.2f %.2f toe y min %.2f %.2f"% (wp[:,15,1].min(),wp[:,19,1].min(),wp[:,16,1].min(),wp[:,20,1].min()))
tilt=np.degrees(np.arccos(np.clip((wp[:,4]-wp[:,0])[:,1]/np.linalg.norm(wp[:,4]-wp[:,0],axis=1),-1,1)))
print("tilt min %.1f mean %.1f max %.1f"%(tilt.min(),tilt.mean(),tilt.max()))
print("travel f899", np.round(wp[899,0]-wp[0,0],2))
