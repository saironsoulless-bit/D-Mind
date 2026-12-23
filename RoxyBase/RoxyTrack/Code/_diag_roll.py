import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, csv, json
from roxy_model import Roxy, NAMES, qmul, qconj
r=Roxy()
sk=json.load(open(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\roxy_skeleton.json",encoding="utf-8"))
def qrot(q,v):
    x,y,z,w=q; vx,vy,vz=v
    ix=w*vx+y*vz-z*vy; iy=w*vy+z*vx-x*vz; iz=w*vz+x*vy-y*vx; iw=-x*vx-y*vy-z*vz
    return np.array([ix*w+iw*-x+iy*-z-iz*-y, iy*w+iw*-y+iz*-x-ix*-z, iz*w+iw*-z+ix*-y-iy*-x])
man=list(csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v3\dataset_manifest.csv',encoding='utf-8')))
for ds in ('LAFAN1','CMU_MoCap','SomaUniform','BandaiNamco'):
    row=[m for m in man if m['dataset']==ds][0]
    d=np.load(row['npz'],allow_pickle=True); lq=np.asarray(d['local_quat'],float)
    b="Left Elbow"; j=NAMES.index(b); jd=[x for x in r.joints if x['bone']==b][0]; aX=np.array(jd['vec'])
    wqe=np.array(sk[b]["worldQuat"]); arm_dir=np.array(sk["Left Elbow"]["worldPos"])-np.array(sk["Left Arm"]["worldPos"]); arm_dir/=np.linalg.norm(arm_dir)
    e=qrot(qconj(wqe),arm_dir)
    D=qmul(qconj(r.rest_local[b]),lq[0,j]); u=D[:3]/max(np.linalg.norm(D[:3]),1e-9)
    print("%-12s |aX.e|=%.3f |u.e|=%.3f angle(aX,e)=%.0f angle(u,e)=%.0f angle(u,aX)=%.0f"%(ds,abs(aX@e),abs(u@e),np.degrees(np.arccos(abs(aX@e))),np.degrees(np.arccos(abs(u@e))),np.degrees(np.arccos(abs(u@aX)))))
