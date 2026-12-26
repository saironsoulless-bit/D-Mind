import sys, os
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from g1gain_env import make_env, use_position
BC=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc'
qw=np.load(os.path.join(BC,'q_rest_work.npy'))
env=make_env(); print('gain env: max gain %.0f, hip gain %.0f'%(env.m.actuator_gainprm[:,0].max(),env.m.actuator_gainprm[32,0]))
env._cache.clear(); env.set_clip(os.path.join(BC,'stand_work_clip.npz')); env.reset(frame=0)
h=[]
for k in range(150):
    env.step(np.clip(qw,env.lo,env.hi)); h.append(float(env.d.qpos[1]))
    if env.d.qpos[1]<0.6: break
print('PD-hold q_rest_work (g1gain): surv %.2f s, h_min %.3f, h_end %.3f'%(len(h)/30,min(h),env.d.qpos[1]))
