import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from roxy_model import Roxy, NAMES, qmul, qconj
r=Roxy()
d=np.load("walk1_v3.npz",allow_pickle=True); lq=np.asarray(d['local_quat'],float)
for b in ("Left Elbow","Left Knee","Left Arm","Left Shoulder"):
    j=NAMES.index(b); jd=[x for x in r.joints if x['bone']==b]
    D=qmul(qconj(r.rest_local[b]),lq[0,j]); print("%-10s |D| angle %.1f  D axis %s  n_axes %d"%(b,np.degrees(2*np.arccos(np.clip(abs(D[3]),-1,1))),np.round(D[:3]/max(np.linalg.norm(D[:3]),1e-9),2),len(jd)))
