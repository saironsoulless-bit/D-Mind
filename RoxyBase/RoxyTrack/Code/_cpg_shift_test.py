import sys, numpy as np
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from cpg import CpgMatsuoka, cpg_ctrl
ROOT=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'; BC=ROOT+r'\Data\bc'
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
qw=np.load(BC+r'\q_rest_work.npy'); names=[j['name'] for j in env.r.joints]; idx={n:i for i,n in enumerate(names)}
env._cache.clear(); env.set_clip(BC+r'\stand_work_clip.npz')
def run(hip,knee,shift=0.0,wide=0.0,sub=8,n=150):
    env.reset(frame=0); c=CpgMatsuoka(hip_amp_deg=hip, knee_amp_deg=knee); nstep=0; tl=[]; hL=[]; xs=[]
    for k in range(n):
        for s in range(sub): a,b=c.step(1/30/sub)
        ctrl=cpg_ctrl(qw, idx, a, b, c.hip_amp, c.knee_amp)
        if wide: ctrl[idx['Left_leg_Z']]+=wide; ctrl[idx['Right_leg_Z']]+=wide
        if shift:
            asym=float(a-b)
            ctrl[idx['Left_leg_Z']]+=shift*asym; ctrl[idx['Right_leg_Z']]+=shift*asym
        env.step(np.clip(ctrl, env.lo, env.hi)); nstep+=1
        q=env.d.qpos[env.qadr]; hL.append(float(q[idx['Left_leg_X']]))
        _,quat,t,_=env.model_state(); tl.append(t); xs.append(float(env.d.qpos[0]))
        if env.d.qpos[1]<0.6: break
    return nstep/30, np.degrees(max(hL)-min(hL)), tl[-1], xs[-1]
for wide in (0.0,0.1,0.2,0.3):
    s,a,t,x=run(24,24,wide=wide); print('wide %.1f: surv %.2f amp %.1f tilt %.1f x_end %+.3f'%(wide,s,a,t,x))
for sh in (-0.4,-0.2,0.2,0.4):
    s,a,t,x=run(24,24,shift=sh); print('shift %+.1f: surv %.2f amp %.1f tilt %.1f x_end %+.3f'%(sh,s,a,t,x))
s,a,t,x=run(24,24,wide=0.2,shift=-0.2); print('wide .2 shift -.2: surv %.2f amp %.1f'%(s,a))
