import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, csv
from track_env import RoxyTrackEnv
D=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v3\npz'
man=list(csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v3\dataset_manifest.csv',encoding='utf-8')))
def find(kw,n=1):
    return [r for r in man if kw in r['clip_id']][:n]
clips=[]
clips += find('neutral_idle_loop_001',2)
clips += find('Idle_Right_001',2)
clips += find('100STYLE/Neutral/Neutral_ID',2)
clips += find('inj_torso_drinking_standing',2)
clips += find('SomaUniform/210531/jump_and_land_heavy_001/A001_M',1)
env=RoxyTrackEnv()
print("STATIC-клипы (idle/standing): hold 3 c")
for r in clips:
    try:
        env.set_clip(r['npz']); env.reset(frame=0); a=env.A[0].copy(); hs=[]; md=0
        for k in range(90):
            env.step(a); hs.append(float(env.d.qpos[1])); md=max(md,float(np.max(np.abs(env.d.qpos[env.qadr]-a))))
        print("  %-52s T=%5d h %.3f->%.3f min %.3f dth %.3f %s"%(r['clip_id'][:52],env.T,hs[0],hs[-1],min(hs),md,"OK" if min(hs)>0.55 else "FALL"))
    except Exception as e: print("  ERR",r['clip_id'],e)
# per-frame grounding check
env.set_clip(find('SomaUniform/210531/jump_and_land_heavy_001/A001_M',1)[0]['npz'])
hs=[]
for f in range(0,min(env.T,200),10):
    env.reset(frame=f); hs.append(float(env.d.qpos[1]))
print("per-frame grounded root height (SOMA jump clip): min %.3f max %.3f spread %.3f"%(min(hs),max(hs),max(hs)-min(hs)))
