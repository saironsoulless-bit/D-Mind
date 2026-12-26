import sys, os
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
import roxy_model
from track_env import RoxyTrackEnv
roxy_model.POS_XML=os.path.join(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code','roxy_track_v3_g1gain_sole.xml')
env=RoxyTrackEnv(); env._cache.clear(); env.set_clip(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stand_work_clip.npz'); env.reset(frame=0)
m=env.m; d=env.d
for g in env._sole:
    if '_wide' in m.geom(g).name or 'Toe_1' in m.geom(g).name or 'Toe_2' in m.geom(g).name:
        b=m.geom(g).bodyid; R=d.xmat[b].reshape(3,3)
        print(m.geom(g).name,'body',m.body(b).name,'R[1,:]',np.round(R[1,:],3),'geom_pos',np.round(m.geom_pos[g],4))
print('orig sole height min:', min(float(env._sole_heights(env.d)[i]) for i,g in enumerate(env._sole) if 'wide' not in m.geom(g).name))
