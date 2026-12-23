import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, json
from roxy_model import Roxy, NAMES, qmul, qconj
from track_env import RoxyTrackEnv
import csv
# 1) референс walk1: есть ли flight-фазы (обе стопы в воздухе) и сколько капсул в контакте
env=RoxyTrackEnv(); npz=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\npz\LAFAN1\000065.npz'
from roxy_model import Roxy
_r=Roxy(); d=np.load(npz,allow_pickle=True); Q,A=_r.qpos_seq(d); T=len(Q)
import mujoco
env._cache.clear(); env.set_clip(npz)
soles=env._sole; m=env.m
conts=[]; minys=[]
for t in range(0,T,3):
    env.d.qpos[:]=Q[t]; env.d.qvel[:]=0; env.mj.mj_forward(m,env.d)
    # grounding as in reset
    ys=[]
    for g in soles:
        c=env.d.geom_xpos[g]; R=env.d.geom_xmat[g].reshape(3,3)
        ys.append(c[1]-(abs(R[1,2])*m.geom_size[g,1]+m.geom_size[g,0]))
    off=min(ys); env.d.qpos[1]-=off; env.mj.mj_forward(m,env.d)
    ys=[]
    for g in soles:
        c=env.d.geom_xpos[g]; R=env.d.geom_xmat[g].reshape(3,3)
        ys.append(c[1]-(abs(R[1,2])*m.geom_size[g,1]+m.geom_size[g,0]))
    ys=np.array(ys); conts.append(int((ys<0.005).sum())); minys.append(float(ys.min()))
conts=np.array(conts)
print("REF walk1: mean contacts %.2f/6, frac flight(0 contacts) %.3f, min contacts %d, p10 %d"%(
    conts.mean(), (conts==0).mean(), conts.min(), np.percentile(conts,10)))
print("  contacts hist", np.bincount(conts, minlength=7))
# 2) root speed reference vs policy
vref=np.linalg.norm(np.diff(Q[:,0:3],axis=0),axis=1)*30
print("REF root speed: mean %.2f m/s p95 %.2f"%(vref.mean(), np.percentile(vref,95)))
