import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
import bvh2roxy_v2 as B
m=B.parse_bvh(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\raw\lafan1\lafan1\walk1_subject1.bvh",max_frames=900)
pos,rot,lrot=B.fk(m); idx={n:i for i,n in enumerate(m['joints'])}
q=lrot[:,idx['LeftForeArm']]
print("LeftForeArm local quats f0..", np.round(q[:3],3))
q0=q[0]
print("axis over frames:")
for t in (0,50,100,200,300,400,500,600,700):
    d=B.qmul(q[t],B.qconj(q0))
    ax=d[:3]/max(np.linalg.norm(d[:3]),1e-9)
    print("  t%3d angle %.1f axis %s"%(t,np.degrees(2*np.arccos(np.clip(abs(d[3]),-1,1))),np.round(ax,2)))
# also check LeftArm (upper arm) local
