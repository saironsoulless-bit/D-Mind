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
def run(hip,knee,kt,seed=None,sub=8,n=150,record=False):
    env.reset(frame=0); c=CpgMatsuoka(hip_amp_deg=1,knee_amp_deg=1)
    if seed is not None: c.hcoL.xf=seed[0]; c.hcoR.xe=seed[1]
    nstep=0; tl=[]; hL=[]; hR=[]; kL=[]; kR=[]; hs=[]; nc=[]
    for k in range(n):
        for s in range(sub): a,b=c.step(1/30/sub)
        sL=a-mL; sR=b-mR
        ctrl=qw.copy()
        ctrl[idx['Left_leg_X']]  -= np.radians(hip/2.0)*sL
        ctrl[idx['Right_leg_X']] -= np.radians(hip/2.0)*sR
        ctrl[idx['Left_Knee_X']] -= np.radians(knee/2.0)*sL
        ctrl[idx['Right_Knee_X']] -= np.radians(knee/2.0)*sR
        _,quat,td,_=env.model_state()
        ctrl[idx['Left_Foot_X']]  += kt*td*0.01
        ctrl[idx['Right_Foot_X']] += kt*td*0.01
        env.step(np.clip(ctrl, env.lo, env.hi)); nstep+=1
        q=env.d.qpos[env.qadr]; hL.append(float(q[idx['Left_leg_X']])); hR.append(float(q[idx['Right_leg_X']]))
        kL.append(float(q[idx['Left_Knee_X']])); kR.append(float(q[idx['Right_Knee_X']]))
        _,quat,t,_=env.model_state(); tl.append(t); hs.append(float(env.d.qpos[1])); nc.append(env.policy_ncon())
        if env.d.qpos[1]<0.6: break
    hL=np.array(hL);hR=np.array(hR);kL=np.array(kL);kR=np.array(kR);tl=np.array(tl);hs=np.array(hs);nc=np.array(nc)
    # antiphase: correlation between hipL and hipR signals
    corr=float(np.corrcoef(hL,hR)[0,1]) if hL.std()>1e-6 and hR.std()>1e-6 else float('nan')
    d=dict(surv=round(nstep/30,2),hipamp_L=round(float(np.degrees(hL.max()-hL.min())),1),hipamp_R=round(float(np.degrees(hR.max()-hR.min())),1),
           kneeamp_L=round(float(np.degrees(kL.max()-kL.min())),1),kneeamp_R=round(float(np.degrees(kR.max()-kR.min())),1),
           corr_hipLR=round(corr,2),tilt_mean=round(float(tl.mean()),1),tilt_max=round(float(tl.max()),1),h_min=round(float(hs.min()),3),h_end=round(float(hs[-1]),3),
           ncon_mean=round(float(nc.mean()),2))
    if record: d['_trace']=dict(hL=hL.tolist(),hR=hR.tolist(),kL=kL.tolist(),kR=kR.tolist(),tilt=tl.tolist(),h=hs.tolist(),ncon=nc.tolist())
    return d
for cfg in ((46,100,0.12),(44,88,0.20),(46,100,0.12),(46,100,0.12)):
    d=run(*cfg); print(cfg,{k:d[k] for k in ('surv','hipamp_L','hipamp_R','kneeamp_L','kneeamp_R','corr_hipLR','tilt_mean','tilt_max','h_min','ncon_mean')})
# period
d=run(46,100,0.12,record=True); hL=np.array(d['_trace']['hL']); m=hL.mean(); cr=[i for i in range(1,len(hL)) if (hL[i-1]-m)*(hL[i]-m)<0 and hL[i]>hL[i-1]]
print('period hipL %.2f s'%((cr[-1]-cr[0])/30/max(1,len(cr)-1)))
json.dump({k:v for k,v in d.items() if k!='_trace'},open(BC+r'\cpg_winner_eval.json','w'),indent=1)
