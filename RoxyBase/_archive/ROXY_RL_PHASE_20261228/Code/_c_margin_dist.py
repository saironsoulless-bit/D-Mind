import sys, os
HERE=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,HERE)
import roxy_model
roxy_model.POS_XML=os.path.join(HERE,'roxy_track_v3_g1gain_sole.xml')
import numpy as np, torch
from track_env import RoxyTrackEnv
from eval_vel import load_pol
from world_com import support_margin
BC=os.path.join(os.path.dirname(HERE),'Data','bc')
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
for ckf in ('ppo_vel_shape_3c_ck501k.pt','ppo_vel_shape_3c.pt'):
    pol,ck=load_pol(os.path.join(BC,ckf))
    env._cache.clear(); env.set_clip(os.path.join(BC,'stand_work_clip_15s.npz')); env.reset(frame=0)
    ms=[]
    for k in range(450):
        with torch.no_grad(): a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a,env.lo,env.hi)); ms.append(float(support_margin(env)))
        if env.d.qpos[1]<0.6: break
    ms=np.array(ms)
    print('%s: n=%d margin mean %.3f p10 %.3f p50 %.3f min %.3f | frac<-.15 %.2f frac<-.2 %.2f'%(ckf,len(ms),ms.mean(),np.percentile(ms,10),np.percentile(ms,50),ms.min(),(ms<-0.15).mean(),(ms<-0.2).mean()))
