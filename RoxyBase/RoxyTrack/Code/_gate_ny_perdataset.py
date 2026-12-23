import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, csv, json, random
from roxy_model import NAMES, qmul, qconj
sk=json.load(open(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\roxy_skeleton.json",encoding="utf-8"))
def qrot(q,v):
    x,y,z,w=q[...,0],q[...,1],q[...,2],q[...,3]; vx,vy,vz=v[...,0],v[...,1],v[...,2]
    ix=w*vx+y*vz-z*vy; iy=w*vy+z*vx-x*vz; iz=w*vz+x*vy-y*vx; iw=-x*vx-y*vy-z*vz
    return np.stack([ix*w+iw*-x+iy*-z-iz*-y, iy*w+iw*-y+iz*-x-ix*-z, iz*w+iw*-z+ix*-y-iy*-x],-1)
man=list(csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v3\dataset_manifest.csv',encoding='utf-8')))
random.seed(3)
for ds in ('LAFAN1','CMU_MoCap','BandaiNamco','SomaUniform','100STYLE'):
    pool=[r for r in man if r['dataset']==ds]; pick=random.sample(pool,5)
    rows=[]
    for r in pick:
        d=np.load(r['npz'],allow_pickle=True); wq=np.asarray(d['world_quat'],float); T=len(wq)
        out=[]
        for b in ("Left Foot","Right Foot"):
            i=NAMES.index(b); q0=np.array(sk[b]["worldQuat"],float)
            D=qmul(wq[:,i],np.broadcast_to(qconj(q0),(T,4)))
            n=qrot(D,np.broadcast_to(np.array([0.,-1.,0.]),(T,3)))
            out.append(n[:,1])
        ny=np.minimum(out[0],out[1])
        rows.append((round(float(ny[0]),3), round(float(ny[T//2]),3)))
    print("%-11s %s"%(ds, rows))
