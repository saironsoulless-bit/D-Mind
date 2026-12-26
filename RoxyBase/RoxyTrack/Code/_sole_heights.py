import sys, os
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
import roxy_model
from track_env import RoxyTrackEnv
QW=np.load(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\q_rest_work.npy')
roxy_model.POS_XML=os.path.join(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code','roxy_track_v3_g1gain_sole.xml')
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
env._cache.clear(); env.set_clip(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stand_work_clip.npz'); env.reset(frame=0)
ys=env._sole_heights(env.d); print('sole heights at reset:', np.round(ys,4))
for i,g in enumerate(env._sole): print(' ',env.m.geom(g).name, round(float(ys[i]),4))
print('ncon',env.d.ncon)
