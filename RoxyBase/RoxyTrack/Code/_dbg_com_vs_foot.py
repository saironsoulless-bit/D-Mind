import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(); m=env.m; d=env.d
sole=[i for i in range(m.ngeom) if m.geom(i).name.startswith('sole_')]
def minsole(): return min(d.geom_xpos[g][1]-(abs(d.geom_xmat[g].reshape(3,3)[1,2])*m.geom_size[g,1]+m.geom_size[g,0]) for g in sole)
env.set_clip("walk1_v3.npz")
for f in (0,200,300,400,600):
    d.qpos[:]=env.Q[f]; env.mj.mj_forward(m,d); d.qpos[1]-=minsole(); env.mj.mj_forward(m,d)
    com=d.subtree_com[1]
    # stance foot support extents in world: use sole geom centers projected
    pts=[]
    for g in sole:
        if d.geom_xpos[g][1]-m.geom_size[g,0] < 0.01:  # near floor
            pts.append(d.geom_xpos[g][[0,2]])
    pts=np.array(pts)
    print("f%4d com(%.3f,%.3f) sole-near-floor centers x[%.3f..%.3f] z[%.3f..%.3f]"%(f,com[0],com[2],pts[:,0].min(),pts[:,0].max(),pts[:,1].min(),pts[:,1].max()))
