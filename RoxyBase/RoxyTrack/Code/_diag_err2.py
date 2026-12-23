import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from roxy_model import Roxy, NAMES
r=Roxy()
d=np.load(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v3\npz\LAFAN1\000000.npz',allow_pickle=True)
Q,A=r.qpos_seq(d)
bids=[r.m.body(n.replace(' ','_')).id for n in NAMES]
def errs(t):
    r.d.qpos[:]=Q[t]; r.mj.mj_forward(r.m,r.d)
    out=[]
    for i,n in enumerate(NAMES):
        q=r.d.xquat[bids[i]]; w=np.asarray(d['world_quat'][t,i])
        dot=abs(np.dot(q[1:4],w[:3])+q[0]*w[3]); out.append(np.degrees(2*np.arccos(np.clip(dot,-1,1))))
    return np.array(out)
for t in (0,10,20,30):
    e=errs(t); print("t",t,"max %.1f"%e.max(),"worst",[(NAMES[i],round(float(e[i]),1)) for i in np.argsort(-e)[:5]])
print("angles clip:", int(((A<=r.lo+1e-9)|(A>=r.hi-1e-9)).sum()),"of",A.size)
for i,j in enumerate(r.joints):
    c=((A[:,i]<=r.lo[i]+1e-9)|(A[:,i]>=r.hi[i]-1e-9)).sum()
    if c>10: print("  clip",j['name'],round(float(r.lo[i]),2),round(float(r.hi[i]),2),c)
