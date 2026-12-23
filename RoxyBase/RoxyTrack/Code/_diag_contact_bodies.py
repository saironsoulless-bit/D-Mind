import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
e=RoxyTrackEnv(); m=e.m
soles=set(e._sole)
foot_bodies={}
for nm in ("Left Foot","Right Foot","Left Toe","Right Toe"):
    bid=m.body(nm.replace(" ","_")).id
    gs=[g for g in range(m.ngeom) if m.geom_bodyid[g]==bid and g in soles]
    foot_bodies[nm]=set(gs)
def bodies_touching(d):
    res=set()
    fid=m.geom("floor").id
    for i in range(d.ncon):
        c=d.contact[i]; g1=int(c.geom1); g2=int(c.geom2)
        if g2==fid: g=g1
        elif g1==fid: g=g2
        else: continue
        for nm,gs in foot_bodies.items():
            if g in gs: res.add(nm)
    return res
for pref,ds in (("LAFAN1/walk1_subject1","walk1"),("SomaUniform/210531/jump_and_land_heavy_001/A001","SOMA jump")):
    import csv
    rows=[r for r in csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\dataset_manifest.csv',encoding='utf-8')) if r['clip_id'].startswith(pref)]
    e._cache.clear(); e.set_clip(rows[0]['npz'])
    nb=[]; 
    for t in range(0,e.T,5):
        e._ensure_ref(); dr=e._dref
        dr.qpos[:]=e.Q[t]; dr.qvel[:]=0; e.mj.mj_forward(m,dr)
        ys=e._sole_heights(dr); dr.qpos[1]-=float(ys.min()); e.mj.mj_forward(m,dr)
        nb.append(len(bodies_touching(dr)))
    nb=np.array(nb); print("%-10s REF: bodies in contact mean %.2f, frac 0 bodies %.2f hist %s"%(ds,nb.mean(),(nb==0).mean(),np.bincount(nb,minlength=5)[:5]))
