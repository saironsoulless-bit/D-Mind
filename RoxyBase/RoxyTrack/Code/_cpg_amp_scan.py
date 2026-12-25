import sys, numpy as np
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from cpg import CpgMatsuoka, cpg_ctrl
ROOT=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'; BC=ROOT+r'\Data\bc'
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
qw=np.load(BC+r'\q_rest_work.npy'); names=[j['name'] for j in env.r.joints]; idx={n:i for i,n in enumerate(names)}
env._cache.clear(); env.set_clip(BC+r'\stand_work_clip.npz')
def run(hip,knee,tag):
    env.reset(frame=0); c=CpgMatsuoka(hip_amp_deg=hip, knee_amp_deg=knee); n=0; hL=[]
    for k in range(150):
        oL,oR=c.step(1/30); ctrl=cpg_ctrl(qw, idx, oL, oR, c.hip_amp, c.knee_amp)
        env.step(np.clip(ctrl, env.lo, env.hi)); n+=1
        hL.append(float(env.d.qpos[env.qadr][idx['Left_leg_X']]))
        if env.d.qpos[1]<0.6: break
    print('%-18s surv %.2f s | hipL amp %.1f deg'%(tag,n/30,np.degrees(max(hL)-min(hL))))
for hip,knee in ((5,5),(8,8),(10,10),(12,12),(14,14),(16,16),(18,18)):
    run(hip,knee,'hip %d knee %d'%(hip,knee))
