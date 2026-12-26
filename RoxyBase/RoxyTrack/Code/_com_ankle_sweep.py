import sys, os
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
import roxy_model
from track_env import RoxyTrackEnv
roxy_model.POS_XML=os.path.join(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code','roxy_track_v3_g1gain_sole.xml')
BC=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc'; QW=np.load(os.path.join(BC,'q_rest_work.npy'))
env=RoxyTrackEnv(); names=[j['name'] for j in env.r.joints]; idx={n:i for i,n in enumerate(names)}
def measure(q):
    env._cache.clear(); env.set_clip(os.path.join(BC,'stand_work_clip.npz')); env.reset(frame=0)
    r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
    env.d.qpos[env.qadr]=q; env.mj.mj_forward(env.m,env.d)
    env.d.qpos[1]-=env._min_sole_y(); env.mj.mj_forward(env.m,env.d)
    com=env.d.subtree_com[1].copy()
    return com, float(env.d.qpos[1])
print('orig CoM x %.3f z %.3f'%tuple(measure(QW.copy())[0][[0,2]]))
for kn,hp in ((-0.2,0.2),(-0.3,0.3),(-0.4,0.4),(-0.5,0.5)):
    for an in (0.0,-0.1,-0.2,0.1,0.2):
        q=QW.copy(); q[idx['Left_Knee_X']]=kn; q[idx['Right_Knee_X']]=kn; q[idx['Left_leg_X']]=hp; q[idx['Right_leg_X']]=hp
        q[idx['Left_Foot_X']]=QW[idx['Left_Foot_X']]+an; q[idx['Right_Foot_X']]=QW[idx['Right_Foot_X']]+an
        com,h=measure(q)
        print('knee %.1f hip %.1f ankle%+.1f: CoM y %.3f x %.3f z %.3f | h %.3f'%(kn,hp,an,com[1],com[0],com[2],h), flush=True)
