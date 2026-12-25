import sys, numpy as np
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from cpg_walk import CpgStepper
ROOT=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'; BC=ROOT+r'\Data\bc'
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
qw=np.load(BC+r'\q_rest_work.npy'); names=[j['name'] for j in env.r.joints]; idx={n:i for i,n in enumerate(names)}
env._cache.clear(); env.set_clip(BC+r'\stand_work_clip.npz')
def run(kt=0.12,hip=46,knee=100):
    env.reset(frame=0); st=CpgStepper(qw, idx, hip_deg=hip, knee_deg=knee, kt=kt); n=0; hs=[]
    for k in range(150):
        ctrl=st.step(1/30, env); env.step(np.clip(ctrl, env.lo, env.hi)); n+=1; hs.append(float(env.d.qpos[1]))
        if env.d.qpos[1]<0.6: break
    return n/30, min(hs)
for kt in (0.10,0.11,0.12,0.13,0.14):
    print('kt %.2f -> surv %.2f'%(kt,run(kt=kt)[0]))
for hip,knee in ((44,100),(46,100),(48,100),(46,96),(46,104),(46,90)):
    print('hip %d knee %d -> surv %.2f'%(hip,knee,run(hip=hip,knee=knee)[0]))
