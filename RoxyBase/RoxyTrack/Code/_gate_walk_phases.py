import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, json
from bvh2roxy_v3 import retarget_bvh_v3, NAMES as VN
from roxy_model import NAMES, qmul, qconj
sk=json.load(open(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\roxy_skeleton.json",encoding="utf-8"))
def qrot(q,v):
    x,y,z,w=q; vx,vy,vz=v
    ix=w*vx+y*vz-z*vy; iy=w*vy+z*vx-x*vz; iz=w*vz+x*vy-y*vx; iw=-x*vx-y*vy-z*vz
    return np.array([ix*w+iw*-x+iy*-z-iz*-y, iy*w+iw*-y+iz*-x-ix*-z, iz*w+iw*-z+ix*-y-iy*-x])
r=retarget_bvh_v3(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\raw\lafan1\lafan1\walk1_subject1.bvh','LAFAN1',max_frames=900,fps_out=30.0)
wq=np.asarray(r['world_quat'],np.float32); rp=np.asarray(r['root_pos'],np.float32); T=len(wq)
i=NAMES.index("Left Foot"); q0=np.array(sk["Left Foot"]["worldQuat"],float)
D=qmul(wq[:,i].astype(float),np.broadcast_to(qconj(q0),(T,4)))
n=np.array([qrot(D[t],np.array([0.,-1.,0.])) for t in range(T)])
tilt=np.degrees(np.arccos(np.clip(-n[:,1],-1,1)))
i_f=int(np.argmin(np.abs(tilt-18)))   # heel strike (toe up)
i_m=int(np.argmin(np.abs(tilt-6)))    # flat mid-stance
i_t=int(np.argmax(tilt))              # toe-off (heel up)
print("frames: heel %.1f@%d  flat %.1f@%d  toeoff %.1f@%d"%(tilt[i_f],i_f,tilt[i_m],i_m,tilt[i_t],i_t))
D2=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\unity\Assets\StreamingAssets\v2'
arr=np.concatenate([wq.reshape(T,84),rp],axis=1).astype(np.float32)
with open(D2+r'\LAFAN1_walk1_subject1.bin','wb') as f:
    np.array([T,21],dtype=np.int32).tofile(f); arr.tofile(f)
print("bin written T",T)
