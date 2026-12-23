import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
def track_test(reflex, vest, scale=1.0, seconds=2.0):
    env=RoxyTrackEnv(); r=env.ensure_reflex(reflex, vest)
    if scale!=1.0: r.spring*=scale; r.damper*=scale; r.vest_k*=scale
    env.set_clip(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\npz\LAFAN1\000065.npz'); env.reset(frame=0)
    errs=[]
    for k in range(int(seconds*30)):
        t=min(env.frame,env.T-1); env.step(env.A[t])
        errs.append(float(np.max(np.abs(env.d.qpos[env.qadr]-env.A[min(env.frame,env.T-1)]))))
        if env.d.qpos[1]<0.5: break
    return len(errs)/30.0, float(np.mean(errs)), float(max(errs))
print("PD=ref tracking, effects of reflexes (2s):")
for rf,vest,sc,name in ((False,False,1.0,'off'),(True,True,1.0,'stretch+vest 1.0'),(True,False,1.0,'stretch only'),
                        (True,True,0.1,'stretch+vest 0.1x')):
    t,mn,mx=track_test(rf,vest,sc); print("  %-18s surv %.2fs mean err %.3f max %.3f"%(name,t,mn,mx))
