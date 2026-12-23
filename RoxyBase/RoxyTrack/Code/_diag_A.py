import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from roxy_model import Roxy, NAMES, qmul, qconj
r=Roxy()
d=np.load(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v3\npz\LAFAN1\000000.npz',allow_pickle=True)
lq=np.asarray(d["local_quat"],dtype=float)
A=r.angles_from_local(lq[:3])
for i,j in enumerate(r.joints[:10]): print(i,j['name'],"lo %.2f hi %.2f"%(j['lo'],j['hi']),"A f0 %.2f"%A[0,i])
print("Left Knee idx",[i for i,j in enumerate(r.joints) if j['name']=='Left_Knee_X'])
jk=[j for j in r.joints if j['name']=='Left_Knee_X'][0]; print("axis vec",jk['vec'])
q=qmul(qconj(r.rest_local["Left Knee"]),lq[0,NAMES.index("Left Knee")]); print("D",q)
ax=np.array(jk['vec']); print("2atan2(v.ax,w)",2*np.arctan2(q[:3]@ax,q[3]))
# check axis orthogonality for a 3-axis bone
for b in ("Spine","Left Arm"):
    jj=[j for j in r.joints if j['bone']==b]; M=np.array([j['vec'] for j in jj]); print(b,np.round(M@M.T,3), np.linalg.det(M))
