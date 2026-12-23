import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, json
import bvh2roxy_v2 as B
import hinge_align as HA
from roxy_model import Roxy
r=Roxy(); sk=json.load(open(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\roxy_skeleton.json",encoding="utf-8"))
m=B.parse_bvh(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\raw\lafan1\lafan1\walk1_subject1.bvh")
pos,rot,lrot=B.fk(m); idx={n:i for i,n in enumerate(m['joints'])}
pos=pos.copy(); pos[...,0]*=-1; rot=rot.copy(); rot[...,1]*=-1; rot[...,2]*=-1
k0=75; mp=B.MAP["LAFAN1"]
pos_t=pos[k0:]; rot_t=rot[k0:]; lrot_t=lrot[k0:]; rest_s=pos_t[0]
WP={n:np.array(sk[n]["worldPos"],float) for n in HA_ROXY} if False else None
from bvh2roxy_v3 import NAMES, PARENTS, WQ_T, WP_T
def qm(a,b):
    ax,ay,az,aw=a[...,0],a[...,1],a[...,2],a[...,3]; bx,by,bz,bw=b[...,0],b[...,1],b[...,2],b[...,3]
    return np.stack([aw*bx+ax*bw+ay*bz-az*by, aw*by-ax*bz+ay*bw+az*bx, aw*bz+ax*by-ay*bx+az*bw, aw*bw-ax*bx-ay*by-az*bz],-1)
def qc(q): return np.stack([-q[...,0],-q[...,1],-q[...,2],q[...,3]],-1)
def rx(a): 
    c,s=np.cos(a),np.sin(a); return np.array([[1,0,0],[0,c,-s],[0,s,c]])
restl={b: qm(qc(WQ_T[PARENTS[b]] if PARENTS[b] else np.array([0,0,0,1])), WQ_T[b]) for b in NAMES[1:]}
LIM={j['name']:(j['lo'],j['hi']) for j in r.joints}
for bone,parent,child in (("Left Elbow","Left Arm","Left Hand"),("Right Elbow","Right Arm","Right Hand"),("Left Knee","Left leg","Left Foot"),("Right Knee","Right leg","Right Foot")):
    aX=np.array([x for x in r.joints if x['bone']==bone][0]['vec'])
    sc=idx[mp[bone]]; sp=idx[mp[parent]]
    d=qm(lrot_t[:,sc],np.broadcast_to(qc(lrot_t[0,sc]),(len(lrot_t),4)))
    ang=np.degrees(2*np.arccos(np.clip(np.abs(d[:,3]),-1,1))); k=int(np.argmax(ang))
    axs=d[k,:3]/np.linalg.norm(d[k,:3]); A_s=HA.qrot(rot_t[0,sc],axs)
    vcs=rest_s[idx[mp[child]]]-rest_s[sc]; vcs/=np.linalg.norm(vcs)
    vct=WP_T[child]-WP_T[bone]; vct/=np.linalg.norm(vct)
    vas=rest_s[sc]-rest_s[sp]; vas/=np.linalg.norm(vas)
    vat=WP_T[bone]-WP_T[parent]; vat/=np.linalg.norm(vat)
    Fsp=HA.frame(vas,np.array([0,1.,0])); Ftp=HA.frame(vat,np.array([0,1.,0]))
    best=None
    for sgn in (1.,-1.):
        A_s2=sgn*A_s; A_t2=HA.qrot(WQ_T[bone],aX)
        Fsc=np.stack([vcs,A_s2,np.cross(vcs,A_s2)],1); Ftc=np.stack([vct,A_t2,np.cross(vct,A_t2)],1)
        for pcdeg in np.arange(0,360,10.):
          pc=np.deg2rad(pcdeg); Rc=Fsc@(Ftc@rx(pc)).T; Cc=qm(qm(qc(rot_t[0,sc]),HA.m2q(Rc)),WQ_T[bone])
          for padeg in np.arange(0,360,15.):
            pa=np.deg2rad(padeg); Rp=Fsp@(Ftp@rx(pa)).T; Cp=qm(qm(qc(rot_t[0,sp]),HA.m2q(Rp)),WQ_T[parent])
            D=qm(qm(qm(qc(restl[bone]),qc(Cp)),lrot_t[:,sc]),Cc)
            e=HA.proj_err(D,aX)
            th=np.degrees(2*np.arctan2(D[:,:3]@aX,D[:,3])); th=(th+180)%360-180
            lo,hi=r.lo[r.joints.index([x for x in r.joints if x['bone']==bone][0])],r.hi[r.joints.index([x for x in r.joints if x['bone']==bone][0])]
            frac=np.mean((th>=-np.degrees(lo)*0) if False else ((th>=np.degrees(lo)-2)&(th<=np.degrees(hi)+2)))
            if best is None or e<best[0]: best=(e,pcdeg,padeg,sgn,frac,np.degrees(th.min()),np.degrees(th.max()))
    print("%-12s best err %.1f deg pc %.0f pa %.0f sgn%+.0f  inlim %.2f  th[%.0f..%.0f]"%(bone,best[0],best[1],best[2],best[3],best[4],best[5],best[6]))

