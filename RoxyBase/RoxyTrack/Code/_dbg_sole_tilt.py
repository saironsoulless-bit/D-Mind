import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(); m=env.m; d=env.d
sole=[i for i in range(m.ngeom) if m.geom(i).name.startswith('sole_')]
env.set_clip("walk1_v3.npz")
tilt=[]
for f in range(0,len(env.Q),10):
    d.qpos[:]=env.Q[f]; env.mj.mj_forward(m,d)
    # sole normal = foot geom local "up" - use capsule axis? simpler: use body quat of foot & rest normal
    fb=env.m.body("Left_Foot").id
    # compute from body xmat: rest world normal (0,-1,0) rotated
    R=d.xmat[fb].reshape(3,3); n=R@ (R.T@np.array([0,-1.,0])) if False else None
    # rest orientation quat from meta: wq_t for Left Foot
    import json
    sk=json.load(open(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\roxy_skeleton.json",encoding="utf-8"))
    q0=np.array(sk["Left Foot"]["worldQuat"]); 
    # world normal = R @ q0^-1 @ (0,-1,0)
    def qm(a,b):
        ax,ay,az,aw=a; bx,by,bz,bw=b
        return np.array([aw*bx+ax*bw+ay*bz-az*by, aw*by-ax*bz+ay*bw+az*bx, aw*bz+ax*by-ay*bx+az*bw, aw*bw-ax*bx-ay*by-az*bz])
    # delta = q_world * conj(q0); apply to (0,-1,0)
    qw=d.xquat[fb]  # wxyz
    qw_xy=np.array([qw[1],qw[2],qw[3],qw[0]])
    qc=np.array([-q0[0],-q0[1],-q0[2],q0[3]])
    dd=qm(qw_xy,qc); v=np.array([0,-1.,0])
    x,y,z,w=dd; vx,vy,vz=v
    ix=w*vx+y*vz-z*vy; iy=w*vy+z*vx-x*vz; iz=w*vz+x*vy-y*vx; iw=-x*vx-y*vy-z*vz
    n=np.array([ix*w+iw*-x+iy*-z-iz*-y, iy*w+iw*-y+iz*-x-ix*-z, iz*w+iw*-z+ix*-y-iy*-x])
    tilt.append(np.degrees(np.arccos(np.clip(-n[1],-1,1))))
tilt=np.array(tilt)
print("walk1 Left foot sole tilt from horizontal: mean %.1f min %.1f max %.1f; frac<5deg %.2f"%(tilt.mean(),tilt.min(),tilt.max(),(tilt<5).mean()))
