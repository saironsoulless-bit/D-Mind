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
def run(ab_deg, kt, hip=46.0, knee=100.0, sub=8, seconds=5.0, sgn=1):
    env.reset(frame=0); c=CpgMatsuoka(hip_amp_deg=1.0,knee_amp_deg=1.0)
    n=0; tl=[]; hs=[]; nc=[]; hL=[]; abL=[]
    ab=np.radians(ab_deg)
    for k in range(int(seconds*30)):
        for s in range(sub): a,b=c.step(1/30/sub)
        sL=a-MEAN_L; sR=b-MEAN_R
        ctrl=qw.copy()
        ctrl[idx['Left_leg_X']]-=np.radians(hip/2)*sL; ctrl[idx['Right_leg_X']]-=np.radians(hip/2)*sR
        ctrl[idx['Left_Knee_X']]-=np.radians(knee/2)*sL; ctrl[idx['Right_Knee_X']]-=np.radians(knee/2)*sR
        w=sgn*ab*sL
        ctrl[idx['Left_leg_Z']]+=w; ctrl[idx['Right_leg_Z']]-=w
        _,quat,td,_=env.model_state()
        ctrl[idx['Left_Foot_X']]+=kt*td*0.01; ctrl[idx['Right_Foot_X']]+=kt*td*0.01
        env.step(np.clip(ctrl,env.lo,env.hi)); n+=1
        q=env.d.qpos[env.qadr]; hL.append(float(q[idx['Left_leg_X']])); abL.append(float(q[idx['Left_leg_Z']]))
        _,quat,t,_=env.model_state(); tl.append(t); hs.append(float(env.d.qpos[1])); nc.append(env.policy_ncon())
        if env.d.qpos[1]<0.6: break
    return dict(surv=round(n/30,2),tilt=round(float(np.mean(tl)),1),ncon=round(float(np.mean(nc)),2),hmin=round(float(np.min(hs)),3),
                hipamp=round(float(np.degrees(max(hL)-min(hL))),1), abamp=round(float(np.degrees(max(abL)-min(abL))),1))
res=[]
for ab in (8.0,10.0,12.0,14.0):
    for kt in (0.10,0.12,0.14,0.16,0.18):
        d=run(ab,kt); d.update(ab=ab,kt=kt); res.append(d)
        print('ab %.0f kt %.2f: surv %.2f tilt %.1f ncon %.2f hipamp %.1f abamp %.1f'%(ab,kt,d['surv'],d['tilt'],d['ncon'],d['hipamp'],d['abamp']), flush=True)
ok=[x for x in res if x['surv']>=4.99]
print('5s configs:',len(ok))
for x in ok[:10]: print('  ',x)
json.dump(res,open(os.path.join(BC,'cpg_abduction_ampgrid.json'),'w'),indent=1)
