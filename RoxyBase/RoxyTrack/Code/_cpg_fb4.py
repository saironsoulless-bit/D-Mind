import sys, numpy as np
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from cpg import CpgMatsuoka
ROOT=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'; BC=ROOT+r'\Data\bc'
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
qw=np.load(BC+r'\q_rest_work.npy'); names=[j['name'] for j in env.r.joints]; idx={n:i for i,n in enumerate(names)}
env._cache.clear(); env.set_clip(BC+r'\stand_work_clip.npz')
c0=CpgMatsuoka(hip_amp_deg=1,knee_amp_deg=1); ooL=[];ooR=[]
for k in range(900):
    for s in range(8): a,b=c0.step(1/30/8)
    ooL.append(a); ooR.append(b)
ooL=np.array(ooL);ooR=np.array(ooR); mL,mR=ooL.mean(),ooR.mean()
print('mean L %.3f R %.3f'%(mL,mR))
def run(hip,knee,kt=0.2,kh=0.0,kd=0.0,sub=8,n=150,back=0):
    env.reset(frame=0); c=CpgMatsuoka(hip_amp_deg=1,knee_amp_deg=1); nstep=0; tl=[]; hL=[]; kL=[]
    hist=[]
    for k in range(n):
        for s in range(sub): a,b=c.step(1/30/sub)
        sL=a-mL; sR=b-mR
        hist.append((sL,sR))
        idxb=max(0,len(hist)-1-back); kL_=(hist[idxb][0] if back else sL); kR_=(hist[idxb][1] if back else sR)
        ctrl=qw.copy()
        ctrl[idx['Left_leg_X']]  -= np.radians(hip/2.0)*sL
        ctrl[idx['Right_leg_X']] -= np.radians(hip/2.0)*sR
        ctrl[idx['Left_Knee_X']] -= np.radians(knee/2.0)*kL_
        ctrl[idx['Right_Knee_X']] -= np.radians(knee/2.0)*kR_
        _,quat,td,_=env.model_state()
        corr=kt*td*0.01 + kd*float(env.d.qvel[4])
        ctrl[idx['Left_Foot_X']]  += corr
        ctrl[idx['Right_Foot_X']] += corr
        ctrl[idx['Left_leg_X']]  += kh*td*0.01
        ctrl[idx['Right_leg_X']] += kh*td*0.01
        env.step(np.clip(ctrl, env.lo, env.hi)); nstep+=1
        q=env.d.qpos[env.qadr]; hL.append(float(q[idx['Left_leg_X']])); kL.append(float(q[idx['Left_Knee_X']]))
        _,quat,t,_=env.model_state(); tl.append(t)
        if env.d.qpos[1]<0.6: break
    return nstep/30, np.degrees(max(hL)-min(hL)), np.degrees(max(kL)-min(kL)), tl[-1]
print('kt sweep at hip50 knee70 with knee lag:')
for back in (0,2,4,6):
    s,a,k,t=run(50,70,kt=0.2,back=back); print('  back %d: surv %.2f hipamp %.1f kneeamp %.1f tilt %.1f'%(back,s,a,k,t))
for kh in (0.05,0.1,0.2,-0.1):
    s,a,k,t=run(50,70,kt=0.2,kh=kh); print('  kh %.2f: surv %.2f hipamp %.1f kneeamp %.1f tilt %.1f'%(kh,s,a,k,t))
for kd in (0.02,0.05,0.1,-0.05):
    s,a,k,t=run(50,70,kt=0.2,kd=kd); print('  kd %.2f: surv %.2f hipamp %.1f kneeamp %.1f tilt %.1f'%(kd,s,a,k,t))

