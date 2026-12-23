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
for ds in ('LAFAN1','CMU_MoCap'):
    row=[m for m in man if m['dataset']==ds][0]
    d=np.load(row['npz'],allow_pickle=True); lq=np.asarray(d['local_quat'],float)
    b="Left Elbow"; j=NAMES.index(b); jd=[x for x in r.joints if x['bone']==b][0]
    wq=np.array(sk[b]['worldQuat'])
    for t in (0,10):
        D=qmul(qconj(r.rest_local[b]),lq[t,j]); ax=D[:3]/max(np.linalg.norm(D[:3]),1e-9)
        print(ds,"t",t,"D axis world",np.round(qrot(wq,ax),2),"inv axis world",np.round(qrot(wq,np.array(jd['vec'])),2))
    # bone direction local (elbow->hand) in elbow local frame
    wp=np.array(sk["Left Hand"]["worldPos"])-np.array(sk[b]["worldPos"]); print("  forearm dir world",np.round(wp/np.linalg.norm(wp),2), " in local", np.round(qrot(qconj(wq), wp/np.linalg.norm(wp)),2))
    # where is the bone dir relative to inv axis?
    print("  inv axis local",jd['vec'],"angle to bone dir local", round(float(np.degrees(np.arccos(np.clip(np.dot(np.array(jd['vec']), qrot(qconj(wq),wp/np.linalg.norm(wp))),-1,1)))),1))
