import csv, numpy as np
REF=r"D:\Mind\SAIRON\RoxyBase\Docs\RefCapture"
bones=list(csv.DictReader(open(REF+r"\bones.csv",encoding="utf-8")))
names=[r["name"] for r in bones]; par={r["name"]:(r["parentName"] or None) for r in bones}
idx={n:i for i,n in enumerate(names)}
rows=list(csv.DictReader(open(REF+r"\world_013_R_Walking.csv",encoding="utf-8")))
fr={}
for r in rows: fr.setdefault(int(r["frame"]),{})[r["bone"]]=r
def qmul(a,b):
    ax,ay,az,aw=a[...,0],a[...,1],a[...,2],a[...,3]; bx,by,bz,bw=b[...,0],b[...,1],b[...,2],b[...,3]
    return np.stack([aw*bx+ax*bw+ay*bz-az*by, aw*by-ax*bz+ay*bw+az*bx, aw*bz+ax*by-ay*bx+az*bw, aw*bw-ax*bx-ay*by-az*bz],-1)
def qc(q): return np.stack([-q[...,0],-q[...,1],-q[...,2],q[...,3]],-1)
# apply LOCAL path: compute world from local, compare to csv world
for ff in (0,15,30):
    d=fr[ff]; W={}
    def lq(b): r=d[b]; return np.array([float(r[k]) for k in ("lx","ly","lz","lw")])
    def wq(b): r=d[b]; return np.array([float(r[k]) for k in ("qx","qy","qz","qw")])
    errs=[]
    for n in names:
        p=par[n]; W[n]=lq(n) if p is None else qmul(W[p],lq(n))
        e=np.degrees(2*np.arccos(np.clip(abs(np.dot(W[n],wq(n))),-1,1)))
        if e>1: errs.append((round(e,1),n))
    print("frame",ff,"local->world mismatches:",sorted(errs,reverse=True)[:8])
