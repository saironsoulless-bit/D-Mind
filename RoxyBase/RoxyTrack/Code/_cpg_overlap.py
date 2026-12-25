import sys, numpy as np
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from cpg import CpgMatsuoka
c=CpgMatsuoka(hip_amp_deg=24, knee_amp_deg=24); oL=[];oR=[]
for k in range(150):
    a,b=c.step(1/30); oL.append(a); oR.append(b)
oL=np.array(oL);oR=np.array(oR)
print('frac both>0.5: %.2f | frac L>0.5: %.2f R>0.5: %.2f | frac both<0.2: %.2f'%(((oL>0.5)&(oR>0.5)).mean(),(oL>0.5).mean(),(oR>0.5).mean(),((oL<0.2)&(oR<0.2)).mean()))
print('oL[:20]',np.round(oL[:20],2)); print('oR[:20]',np.round(oR[:20],2))
# test with full reflexes 1.0
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from cpg import cpg_ctrl
ROOT=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'; BC=ROOT+r'\Data\bc'
for rs in (1.0,0.3,0.0):
    env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=rs; r.damper*=rs; r.vest_k*=rs
    qw=np.load(BC+r'\q_rest_work.npy'); names=[j['name'] for j in env.r.joints]; idx={n:i for i,n in enumerate(names)}
    env._cache.clear(); env.set_clip(BC+r'\stand_work_clip.npz'); env.reset(frame=0)
    cc=CpgMatsuoka(hip_amp_deg=24,knee_amp_deg=24); n=0
    for k in range(150):
        a,b=cc.step(1/30); ctrl=cpg_ctrl(qw, idx, a, b, cc.hip_amp, cc.knee_amp)
        env.step(np.clip(ctrl, env.lo, env.hi)); n+=1
        if env.d.qpos[1]<0.6: break
    print('reflex %.1f: CPG 24deg surv %.2f s'%(rs,n/30))
