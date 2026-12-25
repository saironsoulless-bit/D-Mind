import sys, numpy as np
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from cpg import CpgMatsuoka
ROOT=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'; BC=ROOT+r'\Data\bc'
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
qw=np.load(BC+r'\q_rest_work.npy'); names=[j['name'] for j in env.r.joints]; idx={n:i for i,n in enumerate(names)}
env._cache.clear(); env.set_clip(BC+r'\stand_work_clip.npz')
def run(hip,knee,kp=0.0,kd=0.0,kx=0.0,sub=8,n=150,verbose=False):
    env.reset(frame=0); c=CpgMatsuoka(hip_amp_deg=1,knee_amp_deg=1); nstep=0; tl=[]; hL=[]; xs=[]
    for k in range(n):
        for s in range(sub): a,b=c.step(1/30/sub)
        sL=a/0.5; sR=b/0.5   # o/0.5 in [0,2]; mean ~0.7
        tilt_rad=float(np.arctan2(env.d.qpos[0]*0+env.d.subtree_com[1][0]-env.d.qpos[0]-env.d.subtree_com[1][0],1)) if False else 0.0
        _,quat,td,_=env.model_state()
        # torso forward tilt: compute pitch from chest-hips
        pos,quat,_,_=env.model_state()
        ch=pos[names.index('Chest')] if False else None
        tloc=pos[0]-pos[1]  # chest - hips vector x
        # use root angular velocity pitch (qvel[4]) and root x-velocity
        qv=env.d.qvel
        corr = kp*(float(env.d.qpos[0]-0.0)*0) + kd*qv[4] + kx*qv[0]
        ctrl=qw.copy()
        ctrl[idx['Left_leg_X']]  -= np.radians(hip/2.0)*(sL-1.0)
        ctrl[idx['Right_leg_X']] -= np.radians(hip/2.0)*(sR-1.0)
        ctrl[idx['Left_Knee_X']] -= np.radians(knee/2.0)*(sL-1.0)
        ctrl[idx['Right_Knee_X']] -= np.radians(knee/2.0)*(sR-1.0)
        ctrl[idx['Left_Foot_X']] += corr; ctrl[idx['Right_Foot_X']] += corr
        env.step(np.clip(ctrl, env.lo, env.hi)); nstep+=1
        q=env.d.qpos[env.qadr]; hL.append(float(q[idx['Left_leg_X']]))
        _,quat,t,_=env.model_state(); tl.append(t); xs.append(float(env.d.qpos[0]))
        if env.d.qpos[1]<0.6: break
    return nstep/30, np.degrees(max(hL)-min(hL)), tl[-1], xs[-1]
for kd in (0.05,0.1,0.2,0.4,-0.1,-0.2):
    s,a,t,x=run(24,36,kd=kd); print('kd %.2f: surv %.2f amp %.1f tilt %.1f x %+.2f'%(kd,s,a,t,x))
for kx in (0.1,0.2,0.4,-0.1,-0.2):
    s,a,t,x=run(24,36,kx=kx); print('kx %.2f: surv %.2f amp %.1f tilt %.1f x %+.2f'%(kx,s,a,t,x))
