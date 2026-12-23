import sys, numpy as np
sys.path.insert(0, r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code")
import bvh2roxy_v2 as B
m=B.parse_bvh(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\raw\lafan1\lafan1\walk1_subject1.bvh",max_frames=900)
pos,rot,lrot=B.fk(m)
i=m["joints"].index("Hips")
def yaw(q):
    x,y,z,w=q[...,0],q[...,1],q[...,2],q[...,3]
    return np.degrees(np.arctan2(2*(w*y+x*z),1-2*(y*y+x*x)))
y=yaw(rot[:,i]); d=np.unwrap(y-y[0])
print("SOURCE Hips yaw delta deg: f0 %.1f f450 %.1f f899 %.1f span %.1f"%(d[0],d[450],d[899],d.max()-d.min()))
# also heading direction from hips movement
mv=pos[:,i]-pos[0,i]; print("source travel:", np.round(mv[899],1), "heading deg", round(float(np.degrees(np.arctan2(mv[899,0],mv[899,2]))),1))
d2=np.load(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\walk1_v2.npz",allow_pickle=True)
print("target travel:", np.round(d2["world_pos"][899,0]-d2["world_pos"][0,0],2))
