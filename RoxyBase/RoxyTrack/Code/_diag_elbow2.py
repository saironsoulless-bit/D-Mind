import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, csv
from roxy_model import Roxy, NAMES, qmul, qconj
r=Roxy()
man=list(csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v3\dataset_manifest.csv',encoding='utf-8')))
row=[m for m in man if m['dataset']=='CMU_MoCap'][0]
d=np.load(row['npz'],allow_pickle=True); lq=np.asarray(d['local_quat'],float)
b="Left Elbow"; j=NAMES.index(b); jd=[x for x in r.joints if x['bone']==b][0]; ax=np.array(jd['vec'])
print("axis",ax,"lo hi",jd['lo'],jd['hi'])
for t in (0,10,50):
    D=qmul(qconj(r.rest_local[b]),lq[t,j]); print("t",t,"D",np.round(D,3),"angle",round(float(np.degrees(2*np.arccos(np.clip(abs(D[3]),-1,1)))),1),"proj",round(float(2*np.arctan2(D[:3]@ax,D[3])),3))
A=r.angles_from_local(lq[:60]); i=r.joints.index(jd); print("A elbow", np.round(A[:5,i],3), "minmax", A[:,i].min(), A[:,i].max())
print("raw local elbow quats first:", np.round(lq[:3,j],3))
