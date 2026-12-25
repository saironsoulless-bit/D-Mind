import sys, numpy as np
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from cpg import CpgMatsuoka, cpg_ctrl
ROOT=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'; BC=ROOT+r'\Data\bc'
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
qw=np.load(BC+r'\q_rest_work.npy'); names=[j['name'] for j in env.r.joints]; idx={n:i for i,n in enumerate(names)}
env._cache.clear(); env.set_clip(BC+r'\stand_work_clip.npz')
c=CpgMatsuoka(hip_amp_deg=24.0, knee_amp_deg=24.0)
env.reset(frame=0)
print(' k  oL  oR | hipL hipR kneeL kneeR | h tilt ncon dx dz')
p0=env.d.qpos[[0,2]].copy()
for k in range(60):
    oL,oR=c.step(1/30); ctrl=cpg_ctrl(qw, idx, oL, oR, c.hip_amp, c.knee_amp)
    env.step(np.clip(ctrl, env.lo, env.hi))
    if k%4==0 or env.d.qpos[1]<0.6:
        q=env.d.qpos[env.qadr]; pos,quat,tl,_=env.model_state()
        print('%2d %.2f %.2f | %5.1f %5.1f %5.1f %5.1f | %.3f %5.1f %d %+.3f %+.3f'%(k,oL,oR,
          np.degrees(q[idx['Left_leg_X']]),np.degrees(q[idx['Right_leg_X']]),np.degrees(q[idx['Left_Knee_X']]),np.degrees(q[idx['Right_Knee_X']]),
          env.d.qpos[1],tl,env.policy_ncon(),env.d.qpos[0]-p0[0],env.d.qpos[2]-p0[1]))
    if env.d.qpos[1]<0.6: break
