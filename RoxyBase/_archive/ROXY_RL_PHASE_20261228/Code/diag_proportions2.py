import sys, os, json
sys.path.insert(0, r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import roxy_model
roxy_model.POS_XML=os.path.join(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code','roxy_track_v3_g1gain_sole.xml')
import numpy as np
from track_env import RoxyTrackEnv
BC=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc'
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True)
env._cache.clear(); env.set_clip(os.path.join(BC,'stand_work_clip_15s.npz')); env.reset(frame=0)
d=env.d; m=env.m
m.mj_forward(m,d) if hasattr(m,'mj_forward') else None
import mujoco
mujoco.mj_forward(m,d)
print('total mass %.3f'%float(np.sum(m.body_mass)))
print('subtree_com[1]', d.subtree_com[1].round(3), 'subtree_com[0]', d.subtree_com[0].round(3))
print('body xipos: head %.3f neck %.3f hips %.3f'%(d.xipos[m.body("Head").id][1], d.xipos[m.body("Neck").id][1], d.xipos[m.body("Hips").id][1]))
print('head body xpos', d.xpos[m.body("Head").id].round(3))
# sole geoms size
sg=list(env._sole)
print('sole geoms:', [m.geom(i).name for i in sg])
for i in sg: print('  ', m.geom(i).name, 'size', m.geom_size[i][:2].round(3), 'pos', d.geom_xpos[i].round(3))
print('hip forcerange', float(np.abs(m.actuator_forcerange).max()), '-> per mass', round(float(np.abs(m.actuator_forcerange).max())/float(np.sum(m.body_mass)),2))
# count leg joints: hip/knee/ankle only
names=[m.joint(j).name for j in range(m.njnt)]
leg=[n for n in names if any(k in n for k in ('leg','Knee','Foot','Toe'))]
print('leg joints', leg)
import re
hip_knee_ankle=[n for n in names if ('leg' in n or 'Knee' in n or 'Foot' in n) and 'Toe' not in n]
print('hip/knee/ankle joints', len(hip_knee_ankle), hip_knee_ankle)
print('actuators', m.nu)
res=dict(mass=round(float(np.sum(m.body_mass)),2), com_y=round(float(d.subtree_com[1][1]),3),
         xipos_head=round(float(d.xipos[m.body("Head").id][1]),3), hips_y=round(float(d.xipos[m.body("Hips").id][1]),3),
         hip_force=float(np.abs(m.actuator_forcerange).max()),
         hip_force_per_mass=round(float(np.abs(m.actuator_forcerange).max())/float(np.sum(m.body_mass)),2),
         nu=int(m.nu), hip_knee_ankle_joints=hip_knee_ankle)
json.dump(res, open(os.path.join(BC,'diag_proportions.json'),'w'), indent=1)
print('saved')
