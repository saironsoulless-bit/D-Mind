import sys, os
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
import roxy_model
roxy_model.POS_XML=os.path.join(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code','roxy_track_v3_g1gain.xml')
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(); env._cache.clear(); env.set_clip(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stand_work_clip.npz'); env.reset(frame=0)
m=env.m; d=env.d
for g in env._sole:
    nm=m.geom(g).name
    c=d.geom_xpos[g]; R=d.geom_xmat[g].reshape(3,3)
    a=d.geom_xpos[g]+R@np.array([0,0,0]); 
    # fromto in world
    ft=np.array(m.geom_dataid[g]) if False else None
    print(nm,'world pos',np.round(c,3),'Rz',np.round(R[:,2],2))
print('geom size',[(m.geom(g).name,np.round(m.geom_size[g],3)) for g in env._sole][:2])
print('geom_pos',[(m.geom(g).name,np.round(m.geom_pos[g],3)) for g in env._sole][:2])
