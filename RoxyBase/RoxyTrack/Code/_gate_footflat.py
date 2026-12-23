import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(); m=env.m; d=env.d
env.set_clip("walk1_v3.npz")
idx={j['name']:i for i,j in enumerate(env.r.joints)}
print("Foot joints:",[j['name'] for j in env.r.joints if 'Foot' in j['name']])
# measure foot pitch: sole normal y component at frame 325
def sole_tilts():
    out=[]
    for fb in ('Left_Foot','Right_Foot'):
        R=d.xmat[m.body(fb).id].reshape(3,3)
        # rest sole normal (world) = (0,-1,0) rotated by R * R0^T ; instead use geom axis: capsule axis is horizontal in rest
        out.append(R[1,2])
    return out
env.reset(frame=325)
print("capsule axis y after reset:",np.round(sole_tilts(),3))
# try adjusting Foot_X angle: find which sign flattens
for sign in (1,-1):
    for delta in (5,10,15,20,25):
        env.reset(frame=325); a=env.A[325].copy()
        a[idx['Left_Foot_X']]+=sign*np.radians(delta); a[idx['Right_Foot_X']]+=sign*np.radians(delta)
        a=np.clip(a,env.lo,env.hi)
        hs=[]
        for k in range(60):
            env.step(a); hs.append(float(d.qpos[1]))
        if min(hs)>0.3: print("sign",sign,"delta",delta,"OK h end %.3f min %.3f"%(hs[-1],min(hs)))
