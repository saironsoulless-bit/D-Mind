import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from roxy_model import Roxy, NAMES, qmul, qconj
r=Roxy()
d=np.load(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v3\npz\LAFAN1\000000.npz',allow_pickle=True)
lq=np.asarray(d['local_quat'],float)
for b in ("Left Elbow","Left Knee"):
    jd=[j for j in r.joints if j['bone']==b]; ax=np.array(jd[0]['vec'])
    print("==",b,"n_axes",len(jd),"axis",np.round(ax,3))
    for t in (0,10,20,30):
        D=qmul(qconj(r.rest_local[b]),lq[t,NAMES.index(b)])
        ang=np.degrees(2*np.arccos(np.clip(abs(D[3]),-1,1))); axv=D[:3]/max(np.linalg.norm(D[:3]),1e-12)
        print("  t%d ang %.1f axis-dot-ax %.3f (%.1f deg)"%(t,ang,abs(axv@ax),np.degrees(np.arccos(np.clip(abs(axv@ax),-1,1)))))
