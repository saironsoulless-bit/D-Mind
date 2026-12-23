import csv, os, numpy as np
REF=r"D:\Mind\SAIRON\RoxyBase\Docs\RefCapture"
b=list(csv.DictReader(open(REF+r"\bones.csv",encoding="utf-8")))
names=[r["name"] for r in b]; print("bones",len(names),"unique",len(set(names)))
dups=[n for n in set(names) if names.count(n)>1]; print("dups",dups[:10])
rows=list(csv.DictReader(open(REF+r"\world_013_R_Walking.csv",encoding="utf-8")))
print("cols",list(rows[0].keys()))
fr={}
for r in rows: fr.setdefault(int(r["frame"]),{})[r["bone"]]=r
f0=fr[0]
for bn in ("ROXY_MASTER","Armature","Hips","Spine","Left Foot","Left Hand"):
    r=f0[bn]; print(bn, "local",[round(float(r[k]),3) for k in ("lx","ly","lz","lw")],"worldq",[round(float(r[k]),3) for k in ("qx","qy","qz","qw")],"pos",[round(float(r[k]),3) for k in ("px","py","pz")])
# Hips position over frames
for f in (0,5,10,15,20,25,30):
    r=fr[f]["Hips"]; print("f",f,"Hips pos",round(float(r["px"]),2),round(float(r["py"]),2),round(float(r["pz"]),2))
