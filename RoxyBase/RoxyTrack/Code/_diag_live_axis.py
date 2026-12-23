import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from bvh2roxy_v3 import retarget_bvh_v3, NAMES, qmul, qconj
from roxy_model import Roxy
r=Roxy()
out=retarget_bvh_v3(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\raw\lafan1\lafan1\walk1_subject1.bvh","LAFAN1",max_frames=900,fps_out=30.0)
lq=np.asarray(out['local_quat'],float); T=len(lq); print("T",T)
for b in ("Left Elbow","Left Knee"):
    j=NAMES.index(b)
    def D(t): return qmul(qconj(r.rest_local[b]),lq[t,j])
    D0=D(0); axes=[]
    for t in (20,50,100,200,300,400):
        h=qmul(qconj(D0),D(t)); h=-h if h[3]<0 else h
        ax=h[:3]/max(np.linalg.norm(h[:3]),1e-9); axes.append(ax)
        print("%-11s t%3d ang %5.1f axis %s"%(b,t,np.degrees(2*np.arccos(np.clip(abs(h[3]),-1,1))),np.round(ax,3)))
    A=np.array(axes); print("   axis spread: min dot %.3f"%np.min(A@A.T))
