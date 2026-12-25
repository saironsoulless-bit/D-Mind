import sys, numpy as np
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from cpg import CpgMatsuoka, cpg_ctrl
ROOT=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'; BC=ROOT+r'\Data\bc'
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
qw=np.load(BC+r'\q_rest_work.npy'); names=[j['name'] for j in env.r.joints]; idx={n:i for i,n in enumerate(names)}
env._cache.clear(); env.set_clip(BC+r'\stand_work_clip.npz')
def run(hip,knee,ankle_amp=0.0,sub=8,n=150,yaw=0.0):
    env.reset(frame=0); c=CpgMatsuoka(hip_amp_deg=hip, knee_amp_deg=knee); nstep=0; tl=[]; hL=[]; ncs=[]
    for k in range(n):
        for s in range(sub): a,b=c.step(1/30/sub)
        ctrl=cpg_ctrl(qw, idx, a, b, c.hip_amp, c.knee_amp)
        if ankle_amp:
            # plantarflex swing leg: push off with toe during swing (toe extends)
            ctrl[idx['Left_Toe_X']] += ankle_amp*a; ctrl[idx['Right_Toe_X']] += ankle_amp*b
        env.step(np.clip(ctrl, env.lo, env.hi)); nstep+=1
        q=env.d.qpos[env.qadr]; hL.append(float(q[idx['Left_leg_X']]))
        _,quat,t,_=env.model_state(); tl.append(t); ncs.append(env.policy_ncon())
        if env.d.qpos[1]<0.6: break
    return nstep/30, np.degrees(max(hL)-min(hL)), tl[-1], np.mean(ncs)
for hip,knee in ((24,24),(20,20),(20,15),(15,20),(10,20)):
    s,a,t,nc=run(hip,knee); print('hip %2d knee %2d: surv %.2f amp %.1f tilt %.1f ncon %.1f'%(hip,knee,s,a,t,nc))
for amp in (0.1,0.2,0.3):
    s,a,t,nc=run(24,24,ankle_amp=amp); print('toe-by-phase %.1f: surv %.2f amp %.1f tilt %.1f'%(amp,s,a,t))
