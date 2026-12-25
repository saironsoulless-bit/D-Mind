import sys, json, numpy as np
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from cpg import CpgMatsuoka, cpg_ctrl
ROOT=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'; BC=ROOT+r'\Data\bc'
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
qw=np.load(BC+r'\q_rest_work.npy')
names=[j['name'] for j in env.r.joints]; idx={n:i for i,n in enumerate(names)}
env._cache.clear(); env.set_clip(BC+r'\stand_work_clip.npz'); env.reset(frame=0)
def run(hip_deg, knee_deg, T=1.08, n=150, amp_scale=1.0):
    c=CpgMatsuoka(T=T, hip_amp_deg=hip_deg, knee_amp_deg=knee_deg, amp_scale=amp_scale)
    hipL=[]; hipR=[]; kneeL=[]; kneeR=[]; hs=[]
    for k in range(n):
        oL,oR=c.step(1/30)
        ctrl=cpg_ctrl(qw, idx, oL, oR, c.hip_amp, c.knee_amp)
        env.step(np.clip(ctrl, env.lo, env.hi))
        q=env.d.qpos[env.qadr]
        hipL.append(float(q[idx['Left_leg_X']])); hipR.append(float(q[idx['Right_leg_X']]))
        kneeL.append(float(q[idx['Left_Knee_X']])); kneeR.append(float(q[idx['Right_Knee_X']]))
        hs.append(float(env.d.qpos[1]))
        if env.d.qpos[1]<0.6: break
    return np.array(hipL),np.array(hipR),np.array(kneeL),np.array(kneeR),np.array(hs)
for hip_deg,knee_deg in ((24,24),(20,20),(30,30),(15,15),(24,0),(0,24)):
    env.reset(frame=0)
    hL,hR,kL,kR,h=run(hip_deg,knee_deg)
    n=len(h)
    print('hip %2d knee %2d: n=%3d surv %.2f | hipL %.1f..%.1f (amp %.1f deg) hipR %.1f..%.1f | kneeL %.1f..%.1f (amp %.1f) | h_end %.3f | corr(hipL,hipR) %.2f'%(
      hip_deg,knee_deg,n,n/30,np.degrees(hL.min()),np.degrees(hL.max()),np.degrees(hL.max()-hL.min()),
      np.degrees(hR.min()),np.degrees(hR.max()),np.degrees(kL.min()),np.degrees(kL.max()),np.degrees(kL.max()-kL.min()),h[-1],
      np.corrcoef(hL,kR if False else hR)[0,1] if np.std(hL)>1e-6 and np.std(hR)>1e-6 else float('nan')))
