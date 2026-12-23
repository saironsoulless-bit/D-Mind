import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, json
from roxy_model import Roxy, NAMES, qmul, qconj
r=Roxy()
d=np.load("walk1_v3.npz",allow_pickle=True); lq=np.asarray(d['local_quat'],float)
b="Left Elbow"; j=NAMES.index(b); aX=np.array([x for x in r.joints if x['bone']==b][0]['vec'])
D=[qmul(qconj(r.rest_local[b]),lq[t,j]) for t in (0,20,50,100,200)]
K=D[0]
print("K angle %.1f deg, |axis.aX|=%.3f"%(np.degrees(2*np.arccos(np.clip(abs(K[3]),-1,1))), abs(K[:3]@aX)/max(np.linalg.norm(K[:3]),1e-9)))
for t,Dt in zip((20,50,100,200),D[1:]):
    h=qmul(qconj(K),Dt); ax=h[:3]/max(np.linalg.norm(h[:3]),1e-9)
    print("  t%3d: |axis(conj K*D).aX|=%.3f angle %.1f"%(t,abs(ax@aX),np.degrees(2*np.arccos(np.clip(abs(h[3]),-1,1)))))
# same for knee
b="Left Knee"; j=NAMES.index(b); aX=np.array([x for x in r.joints if x['bone']==b][0]['vec'])
D=[qmul(qconj(r.rest_local[b]),lq[t,j]) for t in (0,20,50,100,200)]
K=D[0]; print("knee K angle %.1f |ax.aX|=%.3f"%(np.degrees(2*np.arccos(np.clip(abs(K[3]),-1,1))), abs(K[:3]@aX)/max(np.linalg.norm(K[:3]),1e-9)))
for t,Dt in zip((20,50,100,200),D[1:]):
    h=qmul(qconj(K),Dt); ax=h[:3]/max(np.linalg.norm(h[:3]),1e-9)
    print("  t%3d |axis(conjK*D).aX|=%.3f"%(t,abs(ax@aX)))
