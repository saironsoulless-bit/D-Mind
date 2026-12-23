import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(); m=env.m; d=env.d
env.set_clip(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v3\npz\SomaUniform\034550.npz')
env.reset(frame=0); a=env.A[0].copy()
# freeze joints perfectly: set qpos to target each step (kinematic test)
d.qpos[env.qadr]=a; d.qvel[env.dadr]=0; env.mj.mj_forward(m,d)
for i in range(d.ncon): print("contact",m.geom(d.contact[i].geom1).name,round(float(d.contact[i].dist),4),np.round(d.contact[i].pos,3))
com=d.subtree_com[1]; print("CoM",np.round(com,3))
lo=[]
for g in env._sole:
    c=d.geom_xpos[g]; R=d.geom_xmat[g].reshape(3,3); rad=m.geom_size[g,0]; hl=m.geom_size[g,1]
    ay=R[1,2]; p=c-np.array([0,rad,0])-R[:,2]*hl*np.sign(ay); lo.append((m.geom(g).name,round(float(p[0]),3),round(float(p[2]),3),round(float(p[1]),4)))
for x in lo: print("  sole",x)
print("COM inside? x range", min(x[1] for x in lo), max(x[1] for x in lo), "z range", min(x[2] for x in lo), max(x[2] for x in lo))
