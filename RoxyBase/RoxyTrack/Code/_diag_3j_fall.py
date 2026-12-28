import sys, os
HERE=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,HERE)
import roxy_model
roxy_model.POS_XML=os.path.join(HERE,'roxy_track_v3_g1gain_sole.xml')
import numpy as np, torch
from track_env import RoxyTrackEnv
from eval_vel import load_pol
from eval_shape_sole import foot_heights
from world_com import support_margins
BC=os.path.join(os.path.dirname(HERE),'Data','bc')
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
pol,ck=load_pol(os.path.join(BC,'ppo_vel_shape_3j.pt'))
env._cache.clear(); env.set_clip(os.path.join(BC,'stand_work_clip_15s.npz')); env.reset(frame=0)
for k in range(450):
    with torch.no_grad(): a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
    env.step(np.clip(a,env.lo,env.hi))
    if k%15==0 or k in (100,110,120,130,132):
        _,q,tilt,_=env.model_state(); w,x,y,z=env.d.qpos[3:7]; yaw=np.degrees(np.arctan2(2*(w*y+x*z),1-2*(y*y+z*z)))
        lat,fwd,xi=support_margins(env)
        vx,vz=float(env.d.qvel[0]),float(env.d.qvel[2])
        print('t %.2f | tilt %5.1f | yaw %+6.0f | vfwd %+.2f | lat_m %+.3f fwd_m %+.3f | z %.2f'%(k/30,tilt,yaw,vx*np.sin(np.radians(yaw))+vz*np.cos(np.radians(yaw)),lat,fwd,z))
    if env.d.qpos[1]<0.6 or float(tilt)>=25: print('TERM at t %.2f'%(k/30)); break
