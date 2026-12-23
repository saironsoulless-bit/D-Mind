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
    a=np.array(a,float); a/=np.linalg.norm(a); return np.r_[a*np.sin(th/2), np.cos(th/2)]
man=list(csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v3\dataset_manifest.csv',encoding='utf-8')))
for ds in ('LAFAN1','CMU_MoCap','SomaUniform','BandaiNamco'):
    row=[m for m in man if m['dataset']==ds][0]
    d=np.load(row['npz'],allow_pickle=True); lq=np.asarray(d['local_quat'],float)
    b="Left Elbow"; j=NAMES.index(b); jd=[x for x in r.joints if x['bone']==b][0]; aX=np.array(jd['vec']); wq=np.array(sk[b]['worldQuat'])
    d0=qrot(qconj(wq), np.array(sk["Left Hand"]["worldPos"])-np.array(sk[b]["worldPos"])); d0/=np.linalg.norm(d0)
    errs=[]; errsd=[]
    for t in range(0,min(len(lq),200),10):
        D=qmul(qconj(r.rest_local[b]),lq[t,j]); d1=qrot(D,d0)
        phi=2*np.arctan2(D[:3]@aX, D[3]); dp=qrot(rotax(aX,phi),d0)
        errsd.append(np.degrees(np.arccos(np.clip(dp@d1,-1,1))))
        p0=d0-(d0@aX)*aX; p1=d1-(d1@aX)*aX
        phi2=np.arctan2(np.cross(p0,p1)@aX, p0@p1)
        errs.append(np.degrees(np.arccos(np.clip((rotax(aX,phi2)@np.r_[0,0,0,0]) if False else qrot(rotax(aX,phi2),d0)@d1,-1,1))))
    print("%-12s proj dir-err mean %.1f | dir-fit err mean %.1f max %.1f"%(ds,np.mean(errsd),np.mean(errs),np.max(errs)))
