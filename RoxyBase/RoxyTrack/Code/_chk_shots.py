import os, numpy as np, struct, csv
from PIL import Image
out=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Player\shots_v2"
for f in sorted(os.listdir(out)):
    im=Image.open(os.path.join(out,f)).convert("RGB"); a=np.asarray(im).astype(int)
    m=(np.abs(a-a[5,5]).sum(2)>25).mean()
    print(f, im.size, "non-bg frac %.3f"%m)
# delta yaw HUD values
def tw(q, q0):
    # xyzw
    a=(-q0[0],-q0[1],-q0[2],q0[3])
    x,y,z,w=q
    # d=q*conj(q0)
    dx=w*a[0]+x*a[3]+y*a[2]-z*a[1]; dy=w*a[1]-x*a[2]+y*a[3]+z*a[0]; dz=w*a[2]+x*a[1]-y*a[0]+z*a[3]; dw=w*a[3]-x*a[0]-y*a[1]-z*a[2]
    if dw<0: dy,dw=-dy,-dw
    return 2*np.degrees(np.arctan2(dy,dw))
D=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\unity\Assets\StreamingAssets\v2"
names=open(D+r"\lafan1_names.txt").read().splitlines(); raw=open(D+r"\LAFAN1_walk1_subject1.bin","rb").read()
N,nb=np.frombuffer(raw[:8],dtype=np.int32); f=np.frombuffer(raw[8:],dtype=np.float32).reshape(N,87)
hi=names.index("Hips"); fi=names.index("Left Foot")
print("LAFAN1 HUD deltas:")
for fr in (0,450,899):
    qh=f[fr,hi*4:hi*4+4]; qf=f[fr,fi*4:fi*4+4]
    print("  f%d Hips %.1f Foot %.1f"%(fr, tw(qh,f[0,hi*4:hi*4+4]), tw(qf,f[0,fi*4:fi*4+4])))
rows=list(csv.DictReader(open(r"D:\Mind\SAIRON\RoxyBase\Docs\RefCapture\world_013_R_Walking.csv",encoding="utf-8")))
fr={}
for r in rows: fr.setdefault(int(r["frame"]),{})[r["bone"]]=r
fs=sorted(fr); q0h=np.array([float(fr[0]["Hips"][k]) for k in ("qx","qy","qz","qw")])
# HUD in viewer: uses _q0 from runtime world rotation = Armature*Hips local. Compute from world quats directly.
q0f=np.array([float(fr[0]["Left Foot"][k]) for k in ("qx","qy","qz","qw")])
print("native HUD deltas:")
for ff in (0,15,30):
    qh=np.array([float(fr[ff]["Hips"][k]) for k in ("qx","qy","qz","qw")]); qf=np.array([float(fr[ff]["Left Foot"][k]) for k in ("qx","qy","qz","qw")])
    print("  f%d Hips %.1f Foot %.1f"%(ff, tw(qh,q0h), tw(qf,q0f)))
