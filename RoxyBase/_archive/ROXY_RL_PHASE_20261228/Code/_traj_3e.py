import sys, os
HERE=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,HERE)
import roxy_model
roxy_model.POS_XML=os.path.join(HERE,'roxy_track_v3_g1gain_sole.xml')
import numpy as np, torch
from track_env import RoxyTrackEnv
from eval_vel import load_pol
from eval_shape_sole import foot_heights
BC=os.path.join(os.path.dirname(HERE),'Data','bc')
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
pol,ck=load_pol(os.path.join(BC,'ppo_vel_shape_3e.pt'))
env._cache.clear(); env.set_clip(os.path.join(BC,'stand_work_clip_15s.npz')); env.reset(frame=0)
p0=env.d.qpos[[0,2]].copy(); ys=[]; yaws=[]; d=[]
for k in range(450):
    with torch.no_grad(): a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
    env.step(np.clip(a,env.lo,env.hi))
    p=env.d.qpos[[0,2]]; ys.append(float(p[1])); w,x,y,z=env.d.qpos[3:7]; yaws.append(np.degrees(np.arctan2(2*(w*y+x*z),1-2*(y*y+z*z))))
    if k%60==0: print('t %.1f root(x,z)=%s yaw %.0f vfwd %.2f'%(k/30,np.round(p,2),yaws[-1],float(env.d.qvel[0])))
print('final root', np.round(env.d.qpos[[0,2]],2), 'p0', np.round(p0,2), 'displacement %.2f'%np.linalg.norm(env.d.qpos[[0,2]]-p0))
print('root path length: %.2f'%sum(np.linalg.norm(np.array(ys)[i+1]-ys[i]) for i in range(len(ys)-1)) if False else '')
print('yaw range %.0f..%.0f'%(min(yaws),max(yaws)))
