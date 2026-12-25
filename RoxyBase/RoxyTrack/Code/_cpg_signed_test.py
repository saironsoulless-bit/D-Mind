import sys, numpy as np
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from cpg import CpgMatsuoka
ROOT=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'; BC=ROOT+r'\Data\bc'
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
qw=np.load(BC+r'\q_rest_work.npy'); names=[j['name'] for j in env.r.joints]; idx={n:i for i,n in enumerate(names)}
env._cache.clear(); env.set_clip(BC+r'\stand_work_clip.npz')
# measure osc stats
c0=CpgMatsuoka(hip_amp_deg=1,knee_amp_deg=1); ooL=[];ooR=[]
for k in range(300):
    for s in range(8): a,b=c0.step(1/30/8)
    ooL.append(a); ooR.append(b)
mL,mR=np.mean(ooL),np.mean(ooR); hL_=(max(ooL)-min(ooL))/2; hR_=(max(ooR)-min(ooR))/2
print('osc mean L %.3f R %.3f half-range L %.3f R %.3f'%(mL,mR,hL_,hR_))
def run(hip_deg,knee_deg,sub=8,n=150):
    env.reset(frame=0); c=CpgMatsuoka(hip_amp_deg=1,knee_amp_deg=1); nstep=0; tl=[]; hL=[]; kL=[]; xs=[]
    for k in range(n):
        for s in range(sub): a,b=c.step(1/30/sub)
        sL=(a-mL)/hL_; sR=(b-mR)/hR_   # ~[-0.7..1.3], mean 0
        ctrl=qw.copy()
        ctrl[idx['Left_leg_X']]  -= np.radians(hip_deg/2.0)*sL
        ctrl[idx['Right_leg_X']] -= np.radians(hip_deg/2.0)*sR
        ctrl[idx['Left_Knee_X']] -= np.radians(knee_deg/2.0)*sL
        ctrl[idx['Right_Knee_X']] -= np.radians(knee_deg/2.0)*sR
        env.step(np.clip(ctrl, env.lo, env.hi)); nstep+=1
        q=env.d.qpos[env.qadr]; hL.append(float(q[idx['Left_leg_X']])); kL.append(float(q[idx['Left_Knee_X']]))
        _,quat,t,_=env.model_state(); tl.append(t); xs.append(float(env.d.qpos[0]))
        if env.d.qpos[1]<0.6: break
    return nstep/30, np.degrees(max(hL)-min(hL)), np.degrees(max(kL)-min(kL)), tl[-1], xs[-1]
for hip,knee in ((24,24),(20,20),(16,16),(12,12),(8,8),(4,4)):
    s,a,k,t,x=run(hip,knee); print('signed hip %2d knee %2d: surv %.2f hipamp %.1f kneeamp %.1f tilt %.1f x %+.2f'%(hip,knee,s,a,k,t,x))
