import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, mujoco
from roxy_model import Roxy
r=Roxy(); m=r.m; d=r.d
d.qpos[:]=m.qpos0; mujoco.mj_forward(m,d)
sole=[i for i in range(m.ngeom) if m.geom(i).name.startswith('sole_')]
for g in sole:
    c=d.geom_xpos[g]; R=d.geom_xmat[g].reshape(3,3); rad=m.geom_size[g,0]; hl=m.geom_size[g,1]
    ay=R[1,2]; p=c-np.array([0,rad,0])-R[:,2]*hl*np.sign(ay)
    print("%-20s lowest y %.4f  axis.y %.3f"%(m.geom(g).name,p[1],R[1,2]))
print("ncon",d.ncon)
