import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from roxy_model import Roxy, NAMES, qmul, qconj
import hinge_align as HA
r=Roxy(); d=np.load("_walk1_hinge.npz",allow_pickle=True); lq=np.asarray(d['local_quat'],float)
for b in ("Left Elbow","Right Elbow","Left Knee","Right Knee"):
    aX=np.array([x for x in r.joints if x['bone']==b][0]['vec'])
    D=qmul(qconj(r.rest_local[b]),lq[:,NAMES.index(b)])
    th=2*np.arctan2(D[:,:3]@aX,D[:,3])
    print("%-12s proj_err %.1f deg | angle: min %.1f max %.1f (deg) mean %.1f"%(b,HA.proj_err(D[::5],aX),np.degrees(th.min()),np.degrees(th.max()),np.degrees(th.mean())))
