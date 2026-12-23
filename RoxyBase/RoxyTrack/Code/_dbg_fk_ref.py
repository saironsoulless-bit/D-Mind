import csv, json, numpy as np
REF=r"D:\Mind\SAIRON\RoxyBase\Docs\RefCapture"
bones=list(csv.DictReader(open(REF+r"\bones.csv",encoding="utf-8")))
names=[r["name"] for r in bones]; par={r["name"]:(r["parentName"] or None) for r in bones}
sk=json.load(open(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\roxy_skeleton.json",encoding="utf-8"))
rows=list(csv.DictReader(open(REF+r"\world_013_R_Walking.csv",encoding="utf-8")))
fr={}
for r in rows: fr.setdefault(int(r["frame"]),{})[r["bone"]]=r
def qmul(a,b):
    ax,ay,az,aw=a[...,0],a[...,1],a[...,2],a[...,3]; bx,by,bz,bw=b[...,0],b[...,1],b[...,2],b[...,3]
    return np.stack([aw*bx+ax*bw+ay*bz-az*by, aw*by-ax*bz+ay*bw+az*bx, aw*bz+ax*by-ay*bx+az*bw, aw*bw-ax*bx-ay*by-az*bz],-1)
def qrot(q,v):
    x,y,z,w=q[...,0],q[...,1],q[...,2],q[...,3]; vx,vy,vz=v[...,0],v[...,1],v[...,2]
    ix=w*vx+y*vz-z*vy; iy=w*vy+z*vx-x*vz; iz=w*vz+x*vy-y*vx; iw=-x*vx-y*vy-z*vz
    return np.stack([ix*w+iw*-x+iy*-z-iz*-y, iy*w+iw*-y+iz*-x-ix*-z, iz*w+iw*-z+ix*-y-iy*-x],-1)
def qconj(q): return np.stack([-q[...,0],-q[...,1],-q[...,2],q[...,3]],-1)
for ff in (0,15,30):
    d=fr[ff]
    def lq(b): r=d[b]; return np.array([float(r[k]) for k in ("lx","ly","lz","lw")])
    def wq(b): r=d[b]; return np.array([float(r[k]) for k in ("qx","qy","qz","qw")])
    def wp(b): r=d[b]; return np.array([float(r[k]) for k in ("px","py","pz")])
    # FK from local quats and rest LOCAL positions derived from roxy_skeleton worldPos: local = inv(parentworld)*(childworld-parentworld)
    order=sorted(names,key=lambda n: bones[[x["name"] for x in bones].index(n)]["index"] if False else 0)
    pos={}; W={}
    for n in names:
        p=par[n]
        if p is None:
            W[n]=lq(n); pos[n]=sk[n]["worldPos"] if n=="ROXY_MASTER" else wp(n)
        else:
            W[n]=qmul(W[p],lq(n))
    # world pos from rest local positions: local_pos = inv(restW_parent)*(restPos_child-restPos_parent)
    rw={n:np.array(sk[n]["worldQuat"],float) for n in names}; rp={n:np.array(sk[n]["worldPos"],float) for n in names}
    P={"ROXY_MASTER":rp["ROXY_MASTER"]}
    for n in names:
        p=par[n]
        if p is None: continue
        loc=qrot(qconj(rw[p]),rp[n]-rp[p])
        delta=qmul(W[p],qconj(rw[p]))
        P[n]=P[p]+qrot(delta,loc)
    H=P["Hips"]; Hcs=wp("Hips")
    off=Hcs-H
    err={n:float(np.linalg.norm(P[n]+off-wp(n))) for n in names}
    worst=sorted(err.items(),key=lambda kv:-kv[1])[:6]
    qerr={n:float(np.degrees(2*np.arccos(np.clip(abs(np.dot(W[n],wq(n))),-1,1)))) for n in names}
    wqworst=sorted(qerr.items(),key=lambda kv:-kv[1])[:4]
    print("frame",ff,"world quat err deg max",round(max(qerr.values()),2),"worst",wqworst)
    print("   positions err max",round(max(err.values()),3)," worst",worst)
    print("   Hips FK",np.round(H,2),"csv",np.round(Hcs,2))
