import sys, numpy as np
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
ROOT=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'; BC=ROOT+r'\Data\bc'
env=RoxyTrackEnv(); names=[j['name'] for j in env.r.joints]; idx={n:i for i,n in enumerate(names)}
qw=np.load(BC+r'\q_rest_work.npy')
env._cache.clear(); env.set_clip(BC+r'\stand_work_clip.npz'); env.reset(frame=0)
m=env.m
lf=m.body('Left_Foot').id; lk=m.body('Left_Knee').id
def probe(jn, delta):
    env.reset(frame=0); q=qw.copy(); q[idx[jn]]+=delta
    env.d.qpos[env.qadr]=q; env.mj.mj_forward(m,env.d)
    return env.d.xpos[lf].copy(), env.d.xpos[lk].copy()
p0=probe('Left_leg_X',0.0)
print('base foot pos',np.round(p0[0],3),'knee',np.round(p0[1],3))
for jn in ('Left_leg_X','Left_leg_Y','Left_leg_Z','Left_Knee_X','Left_Foot_X'):
    for dlt in (0.3,-0.3):
        f,k=probe(jn,dlt)
        print('%-14s %+.1f -> foot d(x,y,z) %s'%(jn,dlt,np.round(f-p0[0],3)))
