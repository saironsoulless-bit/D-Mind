import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from roxy_model import Roxy, NAMES, qmul, qconj, q_to_mat
r=Roxy()
d=np.load(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v3\npz\LAFAN1\000000.npz',allow_pickle=True)
pe,re,A=r.fk_ref(d,max_frames=40)
print("worst frames", np.argsort(-re)[:5], np.round(re[np.argsort(-re)[:5]],1))
print("pos worst frames", np.argsort(-pe)[:5], np.round(pe[np.argsort(-pe)[:5]],3))
# frame with small error?
print("median rot", np.median(re), "median pos", np.median(pe))
bids=[r.m.body(n.replace(' ','_')).id for n in NAMES]
t=int(np.argmax(re)); r.d.qpos[:]=r.qpos_seq(d)[0][t]; r.mj.mj_forward(r.m,r.d)
for i,n in enumerate(NAMES):
    q=r.d.xquat[bids[i]]; w=np.asarray(d['world_quat'][t,i])
    dot=abs(np.dot(q[1:4],w[:3])+q[0]*w[3]); e=np.degrees(2*np.arccos(np.clip(dot,-1,1)))
    if e>1: print("  %-14s rot err %.1f  pos err %.3f"%(n,e,np.linalg.norm(np.asarray(d['world_pos'][t,i])-r.d.xpos[bids[i]])))
# check clipping
Q,A=r.qpos_seq(d)
print("clip count", int(((A<=r.lo+1e-9)|(A>=r.hi-1e-9)).sum()), "of", A.size)
print("idx clip:", [(NAMES[i//3+1] if False else i) for i in np.where((A<=r.lo+1e-9)|(A>=r.hi-1e-9))[0][:10]])
for i in range(r.nu):
    c=((A[:,i]<=r.lo[i]+1e-9)|(A[:,i]>=r.hi[i]-1e-9)).sum()
    if c>5: print(" clip",r.joints[i]['name'],round(float(r.lo[i]),2),round(float(r.hi[i]),2),c)
