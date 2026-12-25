import sys, numpy as np
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from cpg import CpgMatsuoka, cpg_ctrl
ROOT=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'; BC=ROOT+r'\Data\bc'
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
qw=np.load(BC+r'\q_rest_work.npy'); names=[j['name'] for j in env.r.joints]; idx={n:i for i,n in enumerate(names)}
env._cache.clear(); env.set_clip(BC+r'\stand_work_clip.npz')
def run(hip,knee,fb_ank=0.0,fb_hip=0.0,sub=8,n=150):
    env.reset(frame=0); c=CpgMatsuoka(hip_amp_deg=hip, knee_amp_deg=knee); nstep=0; tl=[]; hs=[]; hL=[]
    for k in range(n):
        for s in range(sub): a,b=c.step(1/30/sub)
        ctrl=cpg_ctrl(qw, idx, a, b, c.hip_amp, c.knee_amp)
        # simple balance feedback: root forward velocity and height
        v=env.d.qvel[0:2].copy()
        ctrl[idx['Left_Foot_X']] += fb_ank*np.clip(v[0]*0.5+v[1]*0.2,-0.3,0.3)
        ctrl[idx['Right_Foot_X']] += fb_ank*np.clip(v[0]*0.5+v[1]*0.2,-0.3,0.3)
        ctrl[idx['Left_leg_X']] += fb_hip*v[0]*0.3
        ctrl[idx['Right_leg_X']] += fb_hip*v[0]*0.3
        env.step(np.clip(ctrl, env.lo, env.hi)); nstep+=1
        q=env.d.qpos[env.qadr]; hL.append(float(q[idx['Left_leg_X']]))
        _,quat,t,_=env.model_state(); tl.append(t); hs.append(float(env.d.qpos[1]))
        if env.d.qpos[1]<0.6: break
    return nstep/30, np.degrees(max(hL)-min(hL)), tl[-1]
for fb in (0.0,0.3,0.6,1.0,1.5):
    s,a,t=run(24,24,fb_ank=fb,tag='') if False else run(24,24,fb_ank=fb)
    print('CPG24 fb_ank %.1f: surv %.2f s | amp %.1f | tilt_end %.1f'%(fb,s,a,t))
for fbh in (0.3,0.6,1.0):
    s,a,t=run(24,24,fb_hip=fbh); print('CPG24 fb_hip %.1f: surv %.2f s | amp %.1f | tilt_end %.1f'%(fbh,s,a,t))
