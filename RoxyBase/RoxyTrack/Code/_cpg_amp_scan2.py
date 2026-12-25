import sys, numpy as np
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from cpg import CpgMatsuoka, cpg_ctrl
ROOT=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'; BC=ROOT+r'\Data\bc'
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
qw=np.load(BC+r'\q_rest_work.npy'); names=[j['name'] for j in env.r.joints]; idx={n:i for i,n in enumerate(names)}
env._cache.clear(); env.set_clip(BC+r'\stand_work_clip.npz')
def run(hip,knee,sub=8):
    env.reset(frame=0); c=CpgMatsuoka(hip_amp_deg=hip, knee_amp_deg=knee); n=0; hL=[]; tl=[]
    for k in range(150):
        for s in range(sub): oL,oR=c.step(1/30/sub)
        ctrl=cpg_ctrl(qw, idx, oL, oR, c.hip_amp, c.knee_amp)
        env.step(np.clip(ctrl, env.lo, env.hi)); n+=1
        hL.append(float(env.d.qpos[env.qadr][idx['Left_leg_X']]))
        _,quat,t,_=env.model_state(); tl.append(t)
        if env.d.qpos[1]<0.6: break
    return n/30, np.degrees(max(hL)-min(hL)), tl[-1]
for hip,knee in ((3,3),(4,4),(5,5),(6,6),(8,8),(4,0),(0,4),(6,0),(0,6),(8,0),(0,8),(2,6),(6,2),(0,0)):
    s,a,t=run(hip,knee); print('hip %2d knee %2d: surv %.2f s | hipL amp %.1f | tilt_end %.1f'%(hip,knee,s,a,t))
