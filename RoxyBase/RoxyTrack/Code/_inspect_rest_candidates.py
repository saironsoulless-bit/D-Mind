import sys, json, csv
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
m=env.m; names=[j['name'] for j in env.r.joints]
man=list(csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\dataset_manifest.csv',encoding='utf-8',errors='replace')))
c=['SomaUniform/221125/neutral_idle_loop_001/A073','SomaUniform/220705/Idle_Right_001/A018','SomaUniform/220705/Idle_Right_001/A017','SomaUniform/220705/Idle_Right_001/A019']
for cid in c:
    row=[x for x in man if x['clip_id']==cid][0]
    env._cache.clear(); env.set_clip(row['npz']); T=env.T
    # several frames: choose most stable: check sole heights at frame0, and deviation from qpos0
    for f in (0, T//2):
        env.reset(frame=f); q=env.Q[f][env.qadr].copy(); q0=env.m.qpos0[env.qadr]
        arm=[i for i,n in enumerate(names) if 'Arm' in n or 'Elbow' in n or 'Hand' in n]
        leg=[i for i,n in enumerate(names) if any(k in n for k in ('leg','Knee','Foot','Toe'))]
        torso=[i for i,n in enumerate(names) if any(k in n for k in ('Spine','Chest','Neck','Head'))]
        lf=env.d.xpos[m.body('Left_Foot').id]; rf=env.d.xpos[m.body('Right_Foot').id]
        print("%-44s f%-5d arm_dev %.2f leg_dev %.2f torso_dev %.2f width %.2f"%(cid[-44:],f,np.abs(q[arm]-q0[arm]).mean(),np.abs(q[leg]-q0[leg]).mean(),np.abs(q[torso]-q0[torso]).mean(),np.hypot(lf[0]-rf[0],lf[2]-rf[2])))
