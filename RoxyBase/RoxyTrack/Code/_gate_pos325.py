import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
from roxy_model import NAMES
env=RoxyTrackEnv(); m=env.m; d=env.d
env.set_clip("walk1_v3.npz"); env.reset(frame=325)
npz=np.load("walk1_v3.npz",allow_pickle=True)
print("frame 325: model vs npz world positions")
for i,n in enumerate(NAMES):
    b=d.xpos[m.body(n.replace(' ','_')).id]
    if n in ("Hips","Left Foot","Right Foot","Left Toe","Right Toe","Left Hand","Head"):
        print("  %-11s model %s  npz %s  err %.3f"%(n,np.round(b,3),np.round(np.asarray(npz['world_pos'][325,i]),3),np.linalg.norm(b-np.asarray(npz['world_pos'][325,i]))))
print("CoM",np.round(d.subtree_com[1],3))
