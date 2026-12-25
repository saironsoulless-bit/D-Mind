import sys, numpy as np
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from cpg import CpgMatsuoka, cpg_ctrl
ROOT=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'; BC=ROOT+r'\Data\bc'
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
qw=np.load(BC+r'\q_rest_work.npy'); names=[j['name'] for j in env.r.joints]; idx={n:i for i,n in enumerate(names)}
env._cache.clear(); env.set_clip(BC+r'\stand_work_clip.npz')
# first measure the mean of osc output over a period with substeps
c=CpgMatsuoka(hip_amp_deg=1,knee_amp_deg=1); oL=[];oR=[]
for k in range(300):
    for s in range(8): a,b=c.step(1/30/8)
    oL.append(a); oR.append(b)
mL=np.mean(oL); mR=np.mean(oR); print('mean oL %.3f oR %.3f min %.3f max %.3f'%(mL,mR,min(oL),max(oL)))
def run(hip,knee,center=True,sub=8,n=150):
    env.reset(frame=0); cc=CpgMatsuoka(hip_amp_deg=hip, knee_amp_deg=knee); hL=[]; tl=[]; nstep=0
    for k in range(n):
        for s in range(sub): a,b=cc.step(1/30/sub)
        ca = a-mL if center else a; cb = b-mR if center else b
        ctrl=cpg_ctrl(qw, idx, ca, cb, cc.hip_amp, cc.knee_amp)
        env.step(np.clip(ctrl, env.lo, env.hi)); nstep+=1
        hL.append(float(env.d.qpos[env.qadr][idx['Left_leg_X']]))
        _,quat,t,_=env.model_state(); tl.append(t)
        if env.d.qpos[1]<0.6: break
    return nstep/30, np.degrees(max(hL)-min(hL)), tl[-1]
for hip,knee in ((24,24),(20,20),(15,15),(10,10),(6,6),(3,3)):
    s,a,t=run(hip,knee); print('CENTERED hip %2d knee %2d: surv %.2f s | hipL amp %.1f | tilt_end %.1f'%(hip,knee,s,a,t))
