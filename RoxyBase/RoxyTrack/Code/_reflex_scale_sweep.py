import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
NPZ=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\npz\LAFAN1\000065.npz'
def mp_test(scale, vest=True, seconds=3.0):
    env=RoxyTrackEnv(); r=env.ensure_reflex(True, vest)
    r.spring*=scale; r.damper*=scale; r.vest_k*=scale
    env.set_clip(NPZ); env.reset(frame=0)
    m=env.m; m.actuator_gainprm[:,0]=0.0; m.actuator_biasprm[:,1:3]=0.0
    n=int(seconds*30); hs=[]
    for k in range(n):
        env.step(np.zeros(48)); hs.append(float(env.d.qpos[1]))
        if env.d.qpos[1]<0.6: return len(hs)/30.0
    return len(hs)/30.0
def track_test(scale, vest=True, seconds=2.0):
    env=RoxyTrackEnv(); r=env.ensure_reflex(True, vest)
    r.spring*=scale; r.damper*=scale; r.vest_k*=scale
    env.set_clip(NPZ); env.reset(frame=0)
    errs=[]
    for k in range(int(seconds*30)):
        t=min(env.frame,env.T-1); env.step(env.A[t])
        errs.append(float(np.max(np.abs(env.d.qpos[env.qadr]-env.A[min(env.frame,env.T-1)]))))
        if env.d.qpos[1]<0.5: break
    return len(errs)/30.0, float(np.mean(errs)), float(max(errs))
print("scale | M/P s | PD=ref mean err | max err")
print("  0.0 |  %.2f | %.3f | %.3f"%((lambda t,e:(t,e[0],e[2]))(*track_test(1e-9))[:1]+ (0,0)) if False else "")
t0,m0,x0=track_test(1e-9); print("  0.0 |  %.2f | %.3f | %.3f"%(t0,m0,x0))
for sc in (0.1,0.2,0.3,0.5):
    t=mp_test(sc); tt,mn,mx=track_test(sc)
    print("  %.1f |  %.2f | %.3f | %.3f"%(sc,t,mn,mx))
