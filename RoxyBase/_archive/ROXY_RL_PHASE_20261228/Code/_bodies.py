import sys, os, json
sys.path.insert(0, r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import roxy_model
roxy_model.POS_XML=os.path.join(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code','roxy_track_v3_g1gain_sole.xml')
import numpy as np, mujoco
from track_env import RoxyTrackEnv
BC=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc'
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True)
env._cache.clear(); env.set_clip(os.path.join(BC,'stand_work_clip_15s.npz')); env.reset(frame=0)
m=env.m; d=env.d
print('bodies:')
for i in range(m.nbody):
    print('  %2d %-24s xipos y %.3f'%(i, m.body(i).name, d.xipos[i][1]))
