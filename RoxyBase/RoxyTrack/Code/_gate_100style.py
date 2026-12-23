import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, csv, random, json
from roxy_model import Roxy, NAMES, qmul, qconj
r=Roxy()
man=list(csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\dataset_manifest.csv',encoding='utf-8')))
pool=[m for m in man if m['dataset']=='100STYLE']; random.seed(11); pick=random.sample(pool,20)
sk=json.load(open(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\roxy_skeleton.json",encoding="utf-8"))
def qrot(q,v):
    x,y,z,w=q[...,0],q[...,1],q[...,2],q[...,3]; vx,vy,vz=v[...,0],v[...,1],v[...,2]
    ix=w*vx+y*vz-z*vy; iy=w*vy+z*vx-x*vz; iz=w*vz+x*vy-y*vx; iw=-x*vx-y*vy-z*vz
    return np.stack([ix*w+iw*-x+iy*-z-iz*-y, iy*w+iw*-y+iz*-x-ix*-z, iz*w+iw*-z+ix*-y-iy*-x],-1)
up=[]; rolls=[]; ori=[]; grd=[]
for m in pick:
    d=np.load(m['npz'],allow_pickle=True); wq=np.asarray(d['world_quat'],float); T=len(wq)
    ns=[]
    for b in ("Left Foot","Right Foot"):
        i=NAMES.index(b); q0=np.array(sk[b]["worldQuat"],float)
        D=qmul(wq[:,i],np.broadcast_to(qconj(q0),(T,4)))
        n=qrot(D,np.broadcast_to(np.array([0.,-1.,0.]),(T,3))); ns.append(n); up.append(float((n[:,1]>0).mean()))
    # orientation error after projection (model FK vs ref)
    Q,A=r.qpos_seq(d); bids=[r.m.body(x.replace(' ','_')).id for x in NAMES]
    Tt=min(T,120); errs=[]
    for t in range(0,Tt,4):
        r.d.qpos[:]=Q[t]; r.mj.mj_forward(r.m,r.d)
        for i,x in enumerate(NAMES):
            q=r.d.xquat[bids[i]]; w=wq[t,i]
            errs.append(np.degrees(2*np.arccos(np.clip(abs(np.dot(q[1:4],w[:3])+q[0]*w[3]),-1,1))))
    ori.append(float(np.mean(errs)))
print("100STYLE 20 клипов:")
print("  sole up frac mean %.3f max %.3f (порог <5%%)"%(np.mean(up),np.max(up)))
print("  orientation mean err %.1f° (порог <5°)"%np.mean(ori))
print("  per-clip ori:",np.round(ori,1)[:10])
