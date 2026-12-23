import csv, numpy as np
REF=r"D:\Mind\SAIRON\RoxyBase\Docs\RefCapture"
bones=list(csv.DictReader(open(REF+r"\bones.csv",encoding="utf-8")))
names=[r["name"] for r in bones]; par={r["name"]:r["parentName"] for r in bones}
rows=list(csv.DictReader(open(REF+r"\world_013_R_Walking.csv",encoding="utf-8")))
fr={}
for r in rows: fr.setdefault(int(r["frame"]),{})[r["bone"]]=r
def qmul(a,b):
    ax,ay,az,aw=a[...,0],a[...,1],a[...,2],a[...,3]; bx,by,bz,bw=b[...,0],b[...,1],b[...,2],b[...,3]
    return np.stack([aw*bx+ax*bw+ay*bz-az*by, aw*by-ax*bz+ay*bw+az*bx, aw*bz+ax*by-ay*bx+az*bw, aw*bw-ax*bx-ay*by-az*bz],-1)
f=15
d=fr[f]
def getq(b,k): r=d[b]; return np.array([float(r[k+"x"]),float(r[k+"y"]),float(r[k+"z"]),float(r[k+"w"])])
bad=0
for b in names:
    p=par[b]
    if not p: continue
    w=qmul(getq(p,"q"),getq(b,"l")); q=getq(b,"q")
    dot=abs(float(np.sum(w*q)))
    if dot<0.999: bad+=1
    if dot<0.999 and bad<12: print("MISMATCH",b,"parent",p,"dot",round(dot,4))
print("bad world!=parent*local:",bad,"of",len(names)-1)
# Hips absolute world quats: check yaw progression
for ff in (0,5,10,15,20,25,30):
    q=fr[ff]["Hips"]; print("f",ff,"Hips world",[round(float(q[k]),3) for k in ("qx","qy","qz","qw")],"Armature local",[round(float(fr[ff]["Armature"][k]),3) for k in ("lx","ly","lz","lw")])
