import sys, json, os
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
from cpg import CpgMatsuoka
from cpg_walk import MEAN_L, MEAN_R
ROOT=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'; BC=os.path.join(ROOT,'Data','bc')
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
qw=np.load(os.path.join(BC,'q_rest_work.npy')); names=[j['name'] for j in env.r.joints]; idx={n:i for i,n in enumerate(names)}
env._cache.clear(); env.set_clip(os.path.join(BC,'stand_work_clip.npz'))
def run(ab_deg, phase_off, kt=0.12, hip=46.0, knee=100.0, sub=8, seconds=5.0, sgn=1):
    env.reset(frame=0); c=CpgMatsuoka(hip_amp_deg=1.0,knee_amp_deg=1.0)
    n=0; tl=[]; hs=[]; nc=[]; hL=[]
    ab=np.radians(ab_deg)
    histL=[]; histR=[]
    for k in range(int(seconds*30)):
        for s in range(sub): a,b=c.step(1/30/sub)
        sL=a-MEAN_L; sR=b-MEAN_R
        ctrl=qw.copy()
        ctrl[idx['Left_leg_X']]-=np.radians(hip/2)*sL; ctrl[idx['Right_leg_X']]-=np.radians(hip/2)*sR
        ctrl[idx['Left_Knee_X']]-=np.radians(knee/2)*sL; ctrl[idx['Right_Knee_X']]-=np.radians(knee/2)*sR
        # abduction wave phase-offset from hip swing: use cos-like via previous samples
        histL.append(sL)
        lag=int(round(abs(phase_off)*30/ (2*np.pi)))  # quarter period ~ 8 frames at 1.1s
        i0=max(0,len(histL)-1-lag)
        base=histL[i0] if phase_off!=0 else sL
        # phase_off in radians: approximate using stored signal delayed
        w=sgn*ab*base
        ctrl[idx['Left_leg_Z']]+=w; ctrl[idx['Right_leg_Z']]-=w
        _,quat,td,_=env.model_state()
        ctrl[idx['Left_Foot_X']]+=kt*td*0.01; ctrl[idx['Right_Foot_X']]+=kt*td*0.01
        env.step(np.clip(ctrl,env.lo,env.hi)); n+=1
        hL.append(float(env.d.qpos[env.qadr][idx['Left_leg_X']]))
        _,quat,t,_=env.model_state(); tl.append(t); hs.append(float(env.d.qpos[1])); nc.append(env.policy_ncon())
        if env.d.qpos[1]<0.6: break
    return dict(surv=round(n/30,2),tilt=round(float(np.mean(tl)),1),ncon=round(float(np.mean(nc)),2),hmin=round(float(np.min(hs)),3),
                hipamp=round(float(np.degrees(max(hL)-min(hL))),1))
res=[]
for ab in (10.0,12.0,15.0):
    for lag in (0,4,8,12):
        d=run(ab,phase_off=lag/30*2*np.pi if lag>0 else 0)
        d.update(ab=ab,lag=lag); res.append(d)
        print('ab %.0f lag %2d frames: surv %.2f tilt %.1f ncon %.2f hmin %.3f hipamp %.1f'%(ab,lag,d['surv'],d['tilt'],d['ncon'],d['hmin'],d['hipamp']), flush=True)
json.dump(res,open(os.path.join(BC,'cpg_abduction_lagscan.json'),'w'),indent=1)
