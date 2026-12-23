import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, csv
from roxy_model import Roxy, NAMES
r=Roxy()
man=list(csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v3\dataset_manifest.csv',encoding='utf-8')))
row=[m for m in man if m['dataset']=='CMU_MoCap'][0]
d=np.load(row['npz'],allow_pickle=True); Q,A=r.qpos_seq(d)
bids=[r.m.body(n.replace(' ','_')).id for n in NAMES]
def errs(t):
    r.d.qpos[:]=Q[t]; r.mj.mj_forward(r.m,r.d)
    out=[]
    for i,n in enumerate(NAMES):
        q=r.d.xquat[bids[i]]; w=np.asarray(d['world_quat'][t,i])
        dot=abs(np.dot(q[1:4],w[:3])+q[0]*w[3]); out.append(np.degrees(2*np.arccos(np.clip(dot,-1,1))))
    return np.array(out)
for t in (0,10,50):
    e=errs(t); print("t",t,"max %.1f"%e.max(),[(NAMES[i],round(float(e[i]),1)) for i in np.argsort(-e)[:6]])
# gimbal check: middle angle magnitudes
for b in ("Spine","Chest","Neck","Head","Left Shoulder","Left Arm","Right Shoulder","Right Arm","Left Hand","Right Hand","Left Foot","Right Foot"):
    jd=[j for j in r.joints if j['bone']==b]
    if len(jd)==3:
        iy=r.joints.index(jd[1]); print("%-14s mid angle range %.1f..%.1f"%(b,np.degrees(A[:,iy].min()),np.degrees(A[:,iy].max())))
