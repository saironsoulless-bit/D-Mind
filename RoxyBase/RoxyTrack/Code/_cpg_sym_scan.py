import sys, numpy as np
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from cpg import CpgMatsuoka
ROOT=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'; BC=ROOT+r'\Data\bc'
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
qw=np.load(BC+r'\q_rest_work.npy'); names=[j['name'] for j in env.r.joints]; idx={n:i for i,n in enumerate(names)}
env._cache.clear(); env.set_clip(BC+r'\stand_work_clip.npz')
# osc range from long run: map to [-1,1]
c0=CpgMatsuoka(hip_amp_deg=1,knee_amp_deg=1); ooL=[];ooR=[]
for k in range(600):
    for s in range(8): a,b=c0.step(1/30/8)
    ooL.append(a); ooR.append(b)
ooL=np.array(ooL);ooR=np.array(ooR)
mnL,mxL=ooL.min(),ooL.max(); mnR,mxR=ooR.min(),ooR.max()
print('range L %.3f..%.3f R %.3f..%.3f'%(mnL,mxL,mnR,mxR))
def sym(x,mn,mx): return 2*(x-mn)/(mx-mn)-1
def run(hip,knee,knee_phase=0.0,sub=8,n=150):
    env.reset(frame=0); c=CpgMatsuoka(hip_amp_deg=1,knee_amp_deg=1); nstep=0; tl=[]; hL=[]; kL=[]; xs=[]
    # pre-run to stable phase
    hist=[]
    for k in range(n):
        for s in range(sub): a,b=c.step(1/30/sub)
        sL=sym(a,mnL,mxL); sR=sym(b,mnR,mxR)
        if knee_phase!=0:
            # use delayed knee signal = previous value
            pass
        ctrl=qw.copy()
        ctrl[idx['Left_leg_X']]  -= np.radians(hip/2.0)*sL
        ctrl[idx['Right_leg_X']] -= np.radians(hip/2.0)*sR
        ctrl[idx['Left_Knee_X']] -= np.radians(knee/2.0)*sL
        ctrl[idx['Right_Knee_X']] -= np.radians(knee/2.0)*sR
        env.step(np.clip(ctrl, env.lo, env.hi)); nstep+=1
        q=env.d.qpos[env.qadr]; hL.append(float(q[idx['Left_leg_X']])); kL.append(float(q[idx['Left_Knee_X']]))
        _,quat,t,_=env.model_state(); tl.append(t); xs.append(float(env.d.qpos[0]))
        if env.d.qpos[1]<0.6: break
    return nstep/30, np.degrees(max(hL)-min(hL)), np.degrees(max(kL)-min(kL)), tl[-1], xs[-1]
for hip,knee in ((24,24),(24,30),(20,30),(20,24),(18,26),(22,28),(24,36),(16,24),(12,24)):
    s,a,k,t,x=run(hip,knee); print('hip %2d knee %2d: surv %.2f hipamp %.1f kneeamp %.1f tilt %.1f x %+.2f'%(hip,knee,s,a,k,t,x))
