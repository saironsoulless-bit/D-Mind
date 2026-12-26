import sys, os
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
import roxy_model
from track_env import RoxyTrackEnv
roxy_model.POS_XML=os.path.join(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code','roxy_track_v3_g1gain_sole.xml')
BC=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc'
QW=np.load(os.path.join(BC,'q_rest_work.npy'))
names=[j['name'] for j in RoxyTrackEnv().r.joints] if False else None
env=RoxyTrackEnv(); names=[j['name'] for j in env.r.joints]; idx={n:i for i,n in enumerate(names)}
def apply_and_hold(q, label):
    env._cache.clear(); env.set_clip(os.path.join(BC,'stand_work_clip.npz')); env.reset(frame=0)
    r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
    env.d.qpos[env.qadr]=q; env.mj.mj_forward(env.m,env.d)
    # ground the pose: shift root y so lowest sole touches 0
    env.d.qpos[1]-=env._min_sole_y(); env.mj.mj_forward(env.m,env.d)
    com=float(env.d.subtree_com[1][1]); h=float(env.d.qpos[1])
    n=0; hs=[]
    for k in range(150):
        env.step(np.clip(q,env.lo,env.hi)); n+=1; hs.append(float(env.d.qpos[1]))
        if env.d.qpos[1]<0.6: break
    print('%-30s knee %.2f hip %.2f -> CoM %.3f root h %.3f | PD-hold %.2f s h_min %.3f'%(label,q[idx['Left_Knee_X']],q[idx['Left_leg_X']],com,h,n/30,min(hs)), flush=True)
    return n/30, com
apply_and_hold(QW.copy(),'orig q_work')
for kn,hp in ((-0.20,0.20),(-0.30,0.30),(-0.40,0.40),(-0.50,0.50)):
    q=QW.copy(); q[idx['Left_Knee_X']]=kn; q[idx['Right_Knee_X']]=kn; q[idx['Left_leg_X']]=hp; q[idx['Right_leg_X']]=hp
    q[idx['Left_Foot_X']]=QW[idx['Left_Foot_X']]; q[idx['Right_Foot_X']]=QW[idx['Right_Foot_X']]
    apply_and_hold(q,'knee %.2f hip %.2f'%(kn,hp))
