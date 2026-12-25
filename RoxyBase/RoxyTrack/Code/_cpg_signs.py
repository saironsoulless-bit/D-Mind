import sys, numpy as np
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from cpg import CpgMatsuoka
ROOT=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'; BC=ROOT+r'\Data\bc'
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
qw=np.load(BC+r'\q_rest_work.npy'); names=[j['name'] for j in env.r.joints]; idx={n:i for i,n in enumerate(names)}
env._cache.clear(); env.set_clip(BC+r'\stand_work_clip.npz')
def run(hip,knee,hsign=1,ksign=-1,center=False,sub=8,n=150):
    env.reset(frame=0); c=CpgMatsuoka(hip_amp_deg=1, knee_amp_deg=1); nstep=0; tl=[]; hL=[]; kL=[]; fz=[]
    # mean of osc
    mm=[]; 
    for k in range(150):
        for s in range(sub): a,b=c.step(1/30/sub)
        if center:
            a-=0.347; b-=0.348
        ctrl=qw.copy()
        ctrl[idx['Left_leg_X']]+=hsign*hip*a; ctrl[idx['Right_leg_X']]+=hsign*hip*b
        ctrl[idx['Left_Knee_X']]+=ksign*knee*a; ctrl[idx['Right_Knee_X']]+=ksign*knee*b
        env.step(np.clip(ctrl, env.lo, env.hi)); nstep+=1
        q=env.d.qpos[env.qadr]; hL.append(float(q[idx['Left_leg_X']])); kL.append(float(q[idx['Left_Knee_X']]))
        _,quat,t,_=env.model_state(); tl.append(t); fz.append(float(env.d.qpos[2]))
        if env.d.qpos[1]<0.6: break
    return nstep/30, np.degrees(max(hL)-min(hL)), np.degrees(max(kL)-min(kL)), tl[-1], fz[-1]
for hs,ks in ((1,-1),(-1,-1),(1,1),(-1,1)):
    for hip,knee in ((24,24),(20,20)):
        s,a,k,t,z=run(hip,knee,hs,ks); print('hsign %+d ksign %+d hip %d knee %d: surv %.2f hipamp %.1f kneeamp %.1f tilt %.1f z_end %+.2f'%(hs,ks,hip,knee,s,a,k,t,z))
