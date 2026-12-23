import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
import bvh2roxy_v2 as B
m=B.parse_bvh(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\raw\lafan1\lafan1\walk1_subject1.bvh",max_frames=900)
pos,rot,lrot=B.fk(m); idx={n:i for i,n in enumerate(m['joints'])}
ls=lrot[:,idx['LeftForeArm']]
def ax(h):
    return h[:3]/max(np.linalg.norm(h[:3]),1e-9)
print("from frame 0 (T-pose):")
for t in (75,100,150,200,300,400,600):
    h=B.qmul(B.qconj(ls[0]),ls[t]); print("  t%3d ang %5.1f axis %s"%(t,np.degrees(2*np.arccos(np.clip(abs(h[3]),-1,1))),np.round(ax(h),3)))
print("from frame 75:")
for t in (100,150,200,300,400,600):
    h=B.qmul(B.qconj(ls[75]),ls[t]); print("  t%3d ang %5.1f axis %s"%(t,np.degrees(2*np.arccos(np.clip(abs(h[3]),-1,1))),np.round(ax(h),3)))
print("lrot[0]",np.round(ls[0],3),"lrot[75]",np.round(ls[75],3))
