import sys, numpy as np
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from g1_env import G1Env
env=G1Env()
print('obs_dim',env.obs_dim,'nu',env.nu,'nsub',env.n_substeps,'dt',env.dt)
ob=env.reset(); print('obs shape',ob.shape,'first5',np.round(ob[:5],3))
for k in range(150):
    env.step(np.zeros(env.nu))
    if k%30==0: print('t %.1f h %.3f tilt %.1f vfwd %.3f'%(k/30,env.d.qpos[2],env.info()['tilt'],env.info()['vfwd']))
print('after 5s stand: h %.3f tilt %.1f'%(env.d.qpos[2],env.info()['tilt']))
# ncon check
print('ncon',env.d.ncon,'contacts l/r',env.foot_contacts())
# test forward push reward sensory: tiny action forward
ob=env.reset()
for k in range(120):
    a=np.zeros(env.nu); a[0]=0.3; a[6]=0.3  # hip pitch both
    env.step(a)
print('after hip pitch +0.3 alpha: h %.3f tilt %.1f vfwd %.3f'%(env.d.qpos[2],env.info()['tilt'],env.info()['vfwd']))
