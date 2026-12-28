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
for ckf in ('ppo_vel_shape_3d_ck301k.pt','ppo_vel_shape_3d.pt'):
    pol,ck=load_pol(os.path.join(BC,ckf))
    env._cache.clear(); env.set_clip(os.path.join(BC,'stand_work_clip_15s.npz')); env.reset(frame=0)
    vv=[];ll=[];tt=[];ph=[];xs=[];alt=0;last=None
    for k in range(450):
        with torch.no_grad(): a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a,env.lo,env.hi))
        hl,hr=foot_heights(env); ll.append(max(hl,hr))
        _,q,tilt,_=env.model_state(); tt.append(float(tilt))
        w,x,y,z=env.d.qpos[3:7]; yaw=np.arctan2(2*(w*y+x*z),1-2*(y*y+z*z))
        vv.append(float(env.d.qvel[0])*np.sin(yaw)+float(env.d.qvel[2])*np.cos(yaw))
        s='L' if (hl<0.005 and hr>=0.005) else ('R' if (hr<0.005 and hl>=0.005) else None)
        if s is not None and last is not None and s!=last: alt+=1
        if s is not None: last=s
        xs.append(float(env.d.qpos[0]))
        if env.d.qpos[1]<0.6: break
    print('%-30s surv %.2f | vfwd mean %.3f max %.3f | dist x %.2f | tilt %.1f | alt %d | lift max %.3f mean %.3f'%(ckf,len(vv)/30,np.mean(vv),np.max(vv),xs[-1]-xs[0],np.mean(tt),alt,max(ll),np.mean(ll)))
    print('   vfwd first 20:', np.round(vv[:20],2))
    print('   lift last 20:', np.round(ll[-20:],3))
