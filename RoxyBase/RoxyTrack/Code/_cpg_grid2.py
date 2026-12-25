import sys, numpy as np, json
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from cpg import CpgMatsuoka
ROOT=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'; BC=ROOT+r'\Data\bc'
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
qw=np.load(BC+r'\q_rest_work.npy'); names=[j['name'] for j in env.r.joints]; idx={n:i for i,n in enumerate(names)}
env._cache.clear(); env.set_clip(BC+r'\stand_work_clip.npz')
c0=CpgMatsuoka(hip_amp_deg=1,knee_amp_deg=1); ooL=[];ooR=[]
for k in range(600):
    for s in range(8): a,b=c0.step(1/30/8)
    ooL.append(a); ooR.append(b)
mL,mR=float(np.mean(ooL)),float(np.mean(ooR))
def run(hip,knee,kt,hip_delay=0,sub=8,n=150):
    env.reset(frame=0); c=CpgMatsuoka(hip_amp_deg=1,knee_amp_deg=1); nstep=0; tl=[]; hL=[]; kL=[]; hist=[]
    for k in range(n):
        for s in range(sub): a,b=c.step(1/30/sub)
        sL=a-mL; sR=b-mR
        hist.append((sL,sR))
        i0=max(0,len(hist)-1-hip_delay); hS=hist[i0][0] if hip_delay else sL; hT=hist[i0][1] if hip_delay else sR
        ctrl=qw.copy()
        ctrl[idx['Left_leg_X']]  -= np.radians(hip/2.0)*hS
        ctrl[idx['Right_leg_X']] -= np.radians(hip/2.0)*hT
        ctrl[idx['Left_Knee_X']] -= np.radians(knee/2.0)*sL
        ctrl[idx['Right_Knee_X']] -= np.radians(knee/2.0)*sR
        _,quat,td,_=env.model_state()
        ctrl[idx['Left_Foot_X']]  += kt*td*0.01
        ctrl[idx['Right_Foot_X']] += kt*td*0.01
        env.step(np.clip(ctrl, env.lo, env.hi)); nstep+=1
        q=env.d.qpos[env.qadr]; hL.append(float(q[idx['Left_leg_X']])); kL.append(float(q[idx['Left_Knee_X']]))
        _,quat,t,_=env.model_state(); tl.append(t)
        if env.d.qpos[1]<0.6: break
    return nstep/30, round(float(np.degrees(max(hL)-min(hL))),1), round(float(np.degrees(max(kL)-min(kL))),1), round(float(tl[-1]),1)
res=[]
for hip in (36,40,44,46,48,50,52):
    for knee in (84,88,92,96,100):
        for kt in (0.10,0.12,0.14,0.16,0.18,0.20):
            s,a,k,t=run(hip,knee,kt)
            res.append(dict(hip=hip,knee=knee,kt=kt,surv=round(s,2),hipamp=a,kneeamp=k,tilt=t))
ok=[x for x in res if x['surv']>=4.99 and x['hipamp']>=20 and x['kneeamp']>=20]
print('total',len(res),'success:',len(ok))
for x in sorted(ok,key=lambda x:-(x['hipamp']+x['kneeamp']))[:12]: print(x)
if not ok:
    print('best near:'); 
    for x in sorted(res,key=lambda x:(-x['surv'],-(x['hipamp']+x['kneeamp'])))[:8]: print(x)
json.dump(res,open(BC+r'\cpg_ampgrid2.json','w'),indent=1)
