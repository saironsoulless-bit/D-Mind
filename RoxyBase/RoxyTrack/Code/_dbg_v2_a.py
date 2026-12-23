import sys, numpy as np, json
sys.path.insert(0, r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code")
import bvh2roxy_v2 as B
V=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack"
m=B.parse_bvh(V+r"\Data\raw\lafan1\lafan1\walk1_subject1.bvh",max_frames=5)
pos,rot,lrot=B.fk(m); idx={n:i for i,n in enumerate(m["joints"])}
print("joints", m["joints"])
R_t=np.array([1,0,0.0])
from bvh2roxy_v2 import qrot
for j,nm in enumerate(m["joints"]):
    print(nm, "world rot f0 ang", round(float(np.degrees(2*np.arccos(np.clip(abs(rot[0,j,3]),-1,1)))),1), "pos", np.round(pos[0,j],2))
print("rest offsets:", {n: m["offsets"][i].round(1).tolist() for i,n in enumerate(m["joints"]) if n in ("Hips","Spine","Spine1","Spine2","Neck","Head")})
