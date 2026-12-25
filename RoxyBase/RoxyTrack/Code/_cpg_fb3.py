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
for k in range(600):
    for s in range(8): a,b=c0.step(1/30/8)
    ooL.append(a); ooR.append(b)
ooL=np.array(ooL);ooR=np.array(ooR); mL,mR=ooL.mean(),ooR.mean()
def run(hip,knee,kt=0.0,centered=True,sub=8,n=150):
    env.reset(frame=0); c=CpgMatsuoka(hip_amp_deg=1,knee_amp_deg=1); nstep=0; tl=[]; hL=[]; xs=[]
    for k in range(n):
        for s in range(sub): a,b=c.step(1/30/sub)
        sL=(a-mL) if centered else (a-0.25)
        sR=(b-mR) if centered else (b-0.25)
        ctrl=qw.copy()
        ctrl[idx['Left_leg_X']]  -= np.radians(hip/2.0)*sL
        ctrl[idx['Right_leg_X']] -= np.radians(hip/2.0)*sR
        ctrl[idx['Left_Knee_X']] -= np.radians(knee/2.0)*sL
        ctrl[idx['Right_Knee_X']] -= np.radians(knee/2.0)*sR
        _,quat,td,_=env.model_state()   # td = tilt deg
        # forward tilt means torso leans: check sign from tilt
        ctrl[idx['Left_Foot_X']]  += kt*td*0.01
        ctrl[idx['Right_Foot_X']] += kt*td*0.01
        env.step(np.clip(ctrl, env.lo, env.hi)); nstep+=1
        q=env.d.qpos[env.qadr]; hL.append(float(q[idx['Left_leg_X']]))
        _,quat,t,_=env.model_state(); tl.append(t); xs.append(float(env.d.qpos[0]))
        if env.d.qpos[1]<0.6: break
    return nstep/30, np.degrees(max(hL)-min(hL)), tl[-1], xs[-1]
for kt in (0.0,0.05,0.1,0.2,0.4,-0.1,-0.2):
    s,a,t,x=run(24,36,kt=kt); print('centered kt %.2f: surv %.2f amp %.1f tilt_end %.1f x %+.2f'%(kt,s,a,t,x))
