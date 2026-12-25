import sys, numpy as np
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from cpg import CpgMatsuoka, cpg_ctrl
ROOT=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'; BC=ROOT+r'\Data\bc'
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
qw=np.load(BC+r'\q_rest_work.npy'); names=[j['name'] for j in env.r.joints]; idx={n:i for i,n in enumerate(names)}
env._cache.clear(); env.set_clip(BC+r'\stand_work_clip.npz')
# prep oscillator to steady state then use
def prep():
    c=CpgMatsuoka(hip_amp_deg=1,knee_amp_deg=1)
    for k in range(240):
        for s in range(8): c.step(1/30/8)
    return c
def run(hip,knee,abduct=0.0,sub=8,pre=True,n=150,tag=''):
    env.reset(frame=0); c=CpgMatsuoka(hip_amp_deg=hip, knee_amp_deg=knee)
    if pre:
        for k in range(240):
            for s in range(sub): c.step(1/30/sub)
    hL=[]; tl=[]; hs=[]; nstep=0; yaw=[]
    for k in range(n):
        for s in range(sub): a,b=c.step(1/30/sub)
        ctrl=cpg_ctrl(qw, idx, a, b, c.hip_amp, c.knee_amp)
        if abduct>0:
            # weight shift: abduct both hips opposite to CPG asymmetry
            asym=float(a-b)
            ctrl[idx['Left_leg_Z']]  += abduct*asym
            ctrl[idx['Right_leg_Z']] += abduct*asym
        env.step(np.clip(ctrl, env.lo, env.hi)); nstep+=1
        q=env.d.qpos[env.qadr]; hL.append(float(q[idx['Left_leg_X']]))
        _,quat,t,_=env.model_state(); tl.append(t); hs.append(float(env.d.qpos[1])); yaw.append(float(env.d.qvel[4]))
        if env.d.qpos[1]<0.6: break
    p=env.d.qpos[:3]-np.array([0,0,0])
    print('%-30s pre=%s: surv %.2f s | hipL amp %.1f | tilt_end %.1f | yaw_end %.2f | dpos %s'%(tag,pre,nstep/30,np.degrees(max(hL)-min(hL)),tl[-1],yaw[-1],np.round(env.d.qpos[[0,2]],2)))
run(24,24,tag='24/24 pre'); run(24,24,pre=False,tag='24/24 no-pre'); run(0,24,tag='0/24 pre'); run(24,0,tag='24/0 pre'); run(0,0,tag='0/0 pre')
for ab in (0.1,0.2,0.4):
    run(24,24,abduct=ab,tag='24/24 abduct %.1f'%ab)
