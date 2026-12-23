import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(); m=env.m; d=env.d
env.set_clip(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v3\npz\SomaUniform\034550.npz')
env.reset(frame=0)
print("h",round(float(d.qpos[1]),3),"ncon",d.ncon)
cs=[(m.geom(d.contact[i].geom1).name,m.geom(d.contact[i].geom2).name,np.round(d.contact[i].pos,3),round(float(d.contact[i].dist),4)) for i in range(d.ncon)]
print("contacts:",cs)
com=d.subtree_com[1]; print("CoM",np.round(com,3))
lo=[]
for g in env._sole:
    c=d.geom_xpos[g]; R=d.geom_xmat[g].reshape(3,3); r=m.geom_size[g,0]; hl=m.geom_size[g,1]
    ay=R[1,2]; p=c-np.array([0,r,0])-R[:,2]*hl*np.sign(ay); lo.append((m.geom(g).name,round(float(p[0]),3),round(float(p[2]),3),round(float(p[1]),4)))
for x in lo: print("  ",x)
