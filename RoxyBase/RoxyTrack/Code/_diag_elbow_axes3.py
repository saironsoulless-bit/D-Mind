import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, csv
from roxy_model import Roxy, NAMES, qmul, qconj
r=Roxy()
man=list(csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v3\dataset_manifest.csv',encoding='utf-8')))
for ds in ('LAFAN1','CMU_MoCap','BandaiNamco','SomaUniform'):
    row=[m for m in man if m['dataset']==ds][0]
    d=np.load(row['npz'],allow_pickle=True); lq=np.asarray(d['local_quat'],float)
    b="Left Elbow"; j=NAMES.index(b); jd=[x for x in r.joints if x['bone']==b]
    aX=np.array(jd[0]['vec']); aY=np.array([0,1.,0]); aZ=np.cross(aX,aY); aZ/=np.linalg.norm(aZ)
    D=qmul(qconj(r.rest_local[b]),lq[0,j]); ax=D[:3]/max(np.linalg.norm(D[:3]),1e-9)
    print("%-12s D axis local %s | dots X %.2f Y %.2f Z %.2f | ang %.1f"%(ds,np.round(ax,2),ax@aX,ax@aY,ax@aZ,np.degrees(2*np.arccos(np.clip(abs(D[3]),-1,1)))))
    # also knee
    b="Left Knee"; j=NAMES.index(b); jd=[x for x in r.joints if x['bone']==b]; aX=np.array(jd[0]['vec']); aY=np.array([0,1.,0]); aZ=np.cross(aX,aY); aZ/=np.linalg.norm(aZ)
    D=qmul(qconj(r.rest_local[b]),lq[0,j]); ax=D[:3]/max(np.linalg.norm(D[:3]),1e-9)
    print("   knee D axis %s | dots X %.2f Y %.2f Z %.2f | ang %.1f"%(np.round(ax,2),ax@aX,ax@aY,ax@aZ,np.degrees(2*np.arccos(np.clip(abs(D[3]),-1,1)))))
