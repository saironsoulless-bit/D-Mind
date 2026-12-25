import sys, numpy as np
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
import cpg as CPG
ROOT=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'; BC=ROOT+r'\Data\bc'
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
qw=np.load(BC+r'\q_rest_work.npy'); names=[j['name'] for j in env.r.joints]; idx={n:i for i,n in enumerate(names)}
env._cache.clear(); env.set_clip(BC+r'\stand_work_clip.npz')
def mk(tau,tau_f,w=2.5,beta=2.5,u=1.0):
    c=CPG.CpgMatsuoka(hip_amp_deg=1,knee_amp_deg=1)
    c.hcoL=CPG.HcoMatsuoka(tau=tau,tau_f=tau_f,w=w,beta=beta,u=u,xf=0.05)
    c.hcoR=CPG.HcoMatsuoka(tau=tau,tau_f=tau_f,w=w,beta=beta,u=u,xe=0.05)
    return c
def osc_stats(tau,tau_f):
    c=mk(tau,tau_f); oL=[];oR=[]
    for k in range(900):
        for s in range(8): a,b=c.step(1/30/8)
        oL.append(a); oR.append(b)
    oL=np.array(oL);oR=np.array(oR)
    # estimate period
    m=oL.mean(); cr=[i for i in range(1,len(oL)) if (oL[i-1]-m)*(oL[i]-m)<0 and oL[i]>oL[i-1]]
    T=(cr[-1]-cr[0])*(1/30)/max(1,len(cr)-1) if len(cr)>1 else 0
    return T,oL.mean(),oR.mean(),np.corrcoef(oL,oR)[0,1]
def run(tau,tau_f,hip,knee,kt=0.2,sub=8,n=150,shift=0.0,shift_opp=False):
    env.reset(frame=0); c=mk(tau,tau_f); nstep=0; tl=[]; hL=[]; kL=[]
    # get mean quickly: run 300 steps
    for k in range(300):
        for s in range(sub): a,b=c.step(1/30/sub)
    mL=a*0+0; 
    # use fixed mean from stats=lambda: just capture
    return None
def run2(tau,tau_f,mL,mR,hip,knee,kt=0.2,sub=8,n=150,shift=0.0):
    env.reset(frame=0); c=mk(tau,tau_f); nstep=0; tl=[]; hL=[]; kL=[]
    for k in range(300):
        for s in range(sub): a,b=c.step(1/30/sub)
    for k in range(n):
        for s in range(sub): a,b=c.step(1/30/sub)
        sL=a-mL; sR=b-mR
        ctrl=qw.copy()
        ctrl[idx['Left_leg_X']]  -= np.radians(hip/2.0)*sL
        ctrl[idx['Right_leg_X']] -= np.radians(hip/2.0)*sR
        ctrl[idx['Left_Knee_X']] -= np.radians(knee/2.0)*sL
        ctrl[idx['Right_Knee_X']] -= np.radians(knee/2.0)*sR
        if shift:
            # weight shift lateral: when left leg swings (sL>mean), shift CoM to right foot
            ctrl[idx['Right_leg_Z']] += shift*sL
            ctrl[idx['Left_leg_Z']]  -= shift*sR
        _,quat,td,_=env.model_state()
        ctrl[idx['Left_Foot_X']]  += kt*td*0.01
        ctrl[idx['Right_Foot_X']] += kt*td*0.01
        env.step(np.clip(ctrl, env.lo, env.hi)); nstep+=1
        q=env.d.qpos[env.qadr]; hL.append(float(q[idx['Left_leg_X']])); kL.append(float(q[idx['Left_Knee_X']]))
        _,quat,t,_=env.model_state(); tl.append(t)
        if env.d.qpos[1]<0.6: break
    return nstep/30, np.degrees(max(hL)-min(hL)), np.degrees(max(kL)-min(kL)), tl[-1]
for tau,tau_f in ((0.1,0.3),(0.15,0.45),(0.2,0.6),(0.3,0.9)):
    T,mL,mR,co=osc_stats(tau,tau_f)
    print('tau %.2f tf %.2f: period %.2f s meanL %.3f meanR %.3f corr %.2f'%(tau,tau_f,T,mL,mR,co))
    if T>0:
        s,a,k,t=run2(tau,tau_f,mL,mR,50,70); print('   hip50 knee70: surv %.2f hipamp %.1f kneeamp %.1f tilt %.1f'%(s,a,k,t))
