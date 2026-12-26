import sys, os
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
import roxy_model
from track_env import RoxyTrackEnv
roxy_model.POS_XML=os.path.join(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code','roxy_track_v3_g1gain_sole.xml')
BC=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc'; QW=np.load(os.path.join(BC,'q_rest_work.npy'))
env=RoxyTrackEnv(); names=[j['name'] for j in env.r.joints]; idx={n:i for i,n in enumerate(names)}
def hold(q, trace=False):
    env._cache.clear(); env.set_clip(os.path.join(BC,'stand_work_clip.npz')); env.reset(frame=0)
    r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
    env.d.qpos[env.qadr]=q; env.d.qvel[:]=0; env.mj.mj_forward(env.m,env.d)
    env.d.qpos[1]-=env._min_sole_y(); env.mj.mj_forward(env.m,env.d)
    n=0; out=[]
    for k in range(150):
        env.step(np.clip(q,env.lo,env.hi)); n+=1
        if k%30==0 or env.d.qpos[1]<0.6:
            _,_,t,_=env.model_state(); out.append((k/30,round(float(t),1),round(float(env.d.qpos[1]),3)))
        if env.d.qpos[1]<0.6: break
    return n/30,out
for kn in (-0.05,-0.10,-0.15,-0.20):
    q=QW.copy(); q[idx['Left_Knee_X']]=kn; q[idx['Right_Knee_X']]=kn; q[idx['Left_leg_X']]=QW[idx['Left_leg_X']]-kn*0.5; q[idx['Right_leg_X']]=QW[idx['Right_leg_X']]-kn*0.5
    s,o=hold(q)
    print('knee %.2f: surv %.2f s trace %s'%(kn,s,o[:6]), flush=True)
# check hip angle relation: for crouch, hip flexion = -knee/2 roughly
