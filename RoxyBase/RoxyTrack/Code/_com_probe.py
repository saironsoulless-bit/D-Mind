import sys, os
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
import roxy_model
from track_env import RoxyTrackEnv
roxy_model.POS_XML=os.path.join(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code','roxy_track_v3_g1gain_sole.xml')
QW=np.load(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\q_rest_work.npy')
env=RoxyTrackEnv(); env._cache.clear(); env.set_clip(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stand_work_clip.npz'); env.reset(frame=0)
print('CoM at rest (work pose):', np.round(env.d.subtree_com[1],3), 'root h', round(float(env.d.qpos[1]),3))
names=[j['name'] for j in env.r.joints]; idx={n:i for i,n in enumerate(names)}
print('q_work knee L %.3f R %.3f hip L %.3f R %.3f'%(QW[idx['Left_Knee_X']],QW[idx['Right_Knee_X']],QW[idx['Left_leg_X']],QW[idx['Right_leg_X']]))
print('knee range', env.lo[idx['Left_Knee_X']], env.hi[idx['Left_Knee_X']], '| hip range', env.lo[idx['Left_leg_X']], env.hi[idx['Left_leg_X']])
