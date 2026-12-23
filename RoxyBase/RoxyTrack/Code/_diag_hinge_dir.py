import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, csv, json
from roxy_model import Roxy, NAMES, qmul, qconj
r=Roxy()
sk=json.load(open(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\roxy_skeleton.json",encoding="utf-8"))
def qrot(q,v):
    x,y,z,w=q; vx,vy,vz=v
    ix=w*vx+y*vz-z*vy; iy=w*vy+z*vx-x*vz; iz=w*vz+x*vy-y*vx; iw=-x*vx-y*vy-z*vz
    return np.array([ix*w+iw*-x+iy*-z-iz*-y, iy*w+iw*-y+iz*-x-ix*-z, iz*w+iw*-z+ix*-y-iy*-x])
def rotax(a,th):
    a=np.array(a,float); a/=np.linalg.norm(a); return np.r_[np.cos(th/2), a*np.sin(th/2)]
man=list(csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v3\dataset_manifest.csv',encoding='utf-8')))
for ds in ('LAFAN1','CMU_MoCap','BandaiNamco','SomaUniform'):
    row=[m for m in man if m['dataset']==ds][0]
    d=np.load(row['npz'],allow_pickle=True); lq=np.asarray(d['local_quat'],float)
    b="Left Elbow"; j=NAMES.index(b); jd=[x for x in r.joints if x['bone']==b]; aX=np.array(jd[0]['vec'])
    wq=np.array(sk[b]['worldQuat'])
    d0=qrot(qconj(wq), np.array(sk["Left Hand"]["worldPos"])-np.array(sk[b]["worldPos"])); d0/=np.linalg.norm(d0)
    D=qmul(qconj(r.rest_local[b]),lq[0,j])
    d1=qrot(D,d0)
    phi=2*np.arctan2(D[:3]@aX, D[3])
    dp=qrot(rotax(aX,phi),d0)
    print("%-12s proj phi %.1f deg: dir err %.1f deg | D angle %.1f"%(ds,np.degrees(phi),np.degrees(np.arccos(np.clip(dp@d1,-1,1))),np.degrees(2*np.arccos(np.clip(abs(D[3]),-1,1)))))
