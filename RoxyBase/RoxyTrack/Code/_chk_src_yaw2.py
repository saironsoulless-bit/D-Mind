import sys, numpy as np
sys.path.insert(0, r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code")
import bvh2roxy_v2 as B
m=B.parse_bvh(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\raw\lafan1\lafan1\walk1_subject1.bvh",max_frames=900)
pos,rot,lrot=B.fk(m)
i=m["joints"].index("Hips")
r=rot[:,i].copy(); r[:,1]*=-1; r[:,2]*=-1   # mirror
q0=r[0]
def twist(d):
    if d[3]<0: d=-d
    return 2*np.degrees(np.arctan2(d[1],d[3]))
for f in (0,450,899):
    d=B.qmul(r[f],B.qconj(q0)); print("mirrored SOURCE twist-delta f%d: %.1f"%(f,twist(d)))
print("SOURCE yaw euler delta f450 after mirror:", )
y=np.degrees(np.arctan2(2*(r[:,3]*r[:,1]+r[:,0]*r[:,2]),1-2*(r[:,1]**2+r[:,0]**2))); dy=np.unwrap(y-y[0]); print(dy[450],dy[899])
