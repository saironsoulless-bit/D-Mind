import sys, os
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, mujoco
# G1
m=mujoco.MjModel.from_xml_path(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\_menagerie\menagerie\unitree_g1\scene.xml'); d=mujoco.MjData(m)
mujoco.mj_resetDataKeyframe(m,d,0); mujoco.mj_forward(m,d)
pts=[]
for i in range(m.ngeom):
    b=m.body(m.geom_bodyid[i]).name
    if 'ankle_roll' in b and m.geom_type[i]==2:
        p=d.geom_xpos[i]; pts.append((p[0],p[1]))
pts=np.array(pts); print('G1 contact sphere centers x[%.3f,%.3f] y[%.3f,%.3f] -> width y %.3f length x %.3f'%(pts[:,0].min(),pts[:,0].max(),pts[:,1].min(),pts[:,1].max(),pts[:,1].max()-pts[:,1].min(),pts[:,0].max()-pts[:,0].min()))
# Roxy
import roxy_model
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(); env._cache.clear(); env.set_clip(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stand_work_clip.npz'); env.reset(frame=0)
m2=env.m; d2=env.d
pts=[]
for g in env._sole:
    c=d2.geom_xpos[g]; R=d2.geom_xmat[g].reshape(3,3); ax=R[:,2]*m2.geom_size[g,1]; r=m2.geom_size[g,0]
    for s in (-1,1):
        pts.append((c[0]+s*ax[0]+r*R[0,0]*0, c[2]+s*ax[2]))
pts=np.array(pts); print('Roxy sole capsule endpoints x[%.3f,%.3f] z[%.3f,%.3f] -> width z %.3f length x %.3f'%(pts[:,0].min(),pts[:,0].max(),pts[:,1].min(),pts[:,1].max(),pts[:,1].max()-pts[:,1].min(),pts[:,0].max()-pts[:,0].min()))
print('foot geoms:', [(m2.geom(g).name, np.round(m2.geom_size[g],3)) for g in env._sole])
