import sys, json, csv
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
m=env.m; names=[j['name'] for j in env.r.joints]
man=list(csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\dataset_manifest.csv',encoding='utf-8',errors='replace')))
bad=set(l.split('::')[0].strip() for l in open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\bad_clips.txt',encoding='utf-8') if '::' in l)
idle=[x for x in man if x['clip_id'] not in bad and ('Idle_Right_001/A018' in x['clip_id'] or 'Idle_Right_001/A017' in x['clip_id'] or 'neutral_idle' in x['clip_id'] or 'Idle_Right_001/A019' in x['clip_id'])]
def eval_frame(npz, f):
    env._cache.clear(); env.set_clip(npz); T=env.T
    f=int(min(max(f,0),T-1))
    env.reset(frame=f)
    q=env.d.qpos[env.qadr].copy(); qq=q.copy()
    # stance width & arms & margin
    lf=env.d.xpos[m.body('Left_Foot').id]; rf=env.d.xpos[m.body('Right_Foot').id]
    width=float(np.hypot(lf[0]-rf[0],lf[2]-rf[2]))
    arm=[i for i,n in enumerate(names) if 'Arm' in n or 'Elbow' in n]
    # compare to qpos0 arms
    arm_dev=float(np.mean(np.abs(q[arm]-m.qpos0[env.qadr][arm])))
    mg=env.ref_margin(f)
    # PD hold with ctrl=q
    s=0; hs=[]
    for k in range(150):
        env.step(np.clip(qq,env.lo,env.hi)); s=k+1; hs.append(float(env.d.qpos[1]))
        if env.d.qpos[1]<0.6: break
    return dict(surv=round(s/30.0,2), width=round(width,3), arm_dev=round(arm_dev,2), margin=round(mg,3), h0=round(float(env.Q[f][1]),2))
print("clip | frame | PD-hold(c=q) | width | arm_dev | margin")
for x in idle[:8]:
    for f in (0,):
        try:
            d=eval_frame(x['npz'],f)
            print("%-52s f%d  %s"%(x['clip_id'][-52:],f,d))
        except Exception as e: print("ERR",x['clip_id'][:40],str(e)[:60])
