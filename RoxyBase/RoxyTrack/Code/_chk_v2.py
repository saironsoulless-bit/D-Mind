import sys, numpy as np
sys.path.insert(0, r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code")
from bvh2roxy_v2 import retarget_bvh_v2, qmul, qconj
V=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack"
r=retarget_bvh_v2(V+r"\Data\raw\lafan1\lafan1\walk1_subject1.bvh","LAFAN1",max_frames=900,fps_out=30.0)
np.savez_compressed(V+r"\Code\_walk1_v2.npz", **{k:np.asarray(v) for k,v in r.items() if k!="names"}, names=np.array(r["names"]))
n=r["names"]; wp=r["world_pos"]; wq=r["world_quat"]; T=r["frames"]
print("T",T)
for f in (0,450,899):
    h=wp[f,0]; hd=wp[f,4]; lh=wp[f,8]; rh=wp[f,12]; lf=wp[f,15]; rf=wp[f,19]
    up=hd-h; tilt=np.degrees(np.arccos(np.clip(up[1]/np.linalg.norm(up),-1,1)))
    print(f"f{f} Hips {np.round(h,2)} Head {np.round(hd,2)} tilt {tilt:.1f}deg LHand {np.round(lh,2)} RHand {np.round(rh,2)} LFoot {np.round(lf,2)} RFoot {np.round(rf,2)}")
# feet below floor?
print("min foot y", round(float(min(wp[:,15,1].min(), wp[:,19,1].min())),3), "min toe y", round(float(min(wp[:,16,1].min(), wp[:,20,1].min())),3))
print("hips height range", round(float(wp[:,0,1].min()),2), round(float(wp[:,0,1].max()),2))
# root speed
d=np.linalg.norm(np.diff(wp[:,0,0:3],axis=0),axis=1)*30
print("root speed mean", round(float(d.mean()),2), "m/s")
