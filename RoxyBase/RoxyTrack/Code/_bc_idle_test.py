import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, csv, torch
from track_env import RoxyTrackEnv
from roxy_model import NAMES
from bc_train_fast import Policy
ck=torch.load(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\bc_policy.pt',weights_only=False)
pol=Policy(ck['obs_dim'],ck['act_dim'],ck['hidden']); pol.load_state_dict(ck['state_dict']); pol.eval()
env=RoxyTrackEnv()
man=[r for r in csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\dataset_manifest.csv',encoding='utf-8'))]
def surv(npz, sec=3.0, frame0=0, use_ref_action=False):
    env._cache.clear(); env.set_clip(npz); env.reset(frame=min(frame0,env.T-2))
    n=int(sec*30); s=0
    for k in range(n):
        t=min(env.frame,env.T-1)
        if use_ref_action: a=env.A[t]
        else:
            with torch.no_grad(): a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
        env.step(a); s+=1
        pos,quat,tilt,fy=env.model_state(); rp,rq,rt,rf=env.ref_state(t)
        mp=float(np.linalg.norm(pos-rp,axis=1).mean())
        if mp>0.5 or env.d.qpos[1]<0.6: break
    return s/30.0
idle=['SomaUniform/220705/Idle_Right_001/A017','SomaUniform/221125/neutral_idle_loop_001/A073','SomaUniform/220705/Idle_Right_001/A018']
print("=== static idle: BC vs PD=ref ===")
for cid in idle:
    r=[x for x in man if x['clip_id']==cid]
    if not r: continue
    b=surv(r[0]['npz']); p=surv(r[0]['npz'],use_ref_action=True)
    print("  %-42s BC %.2fs | PD=ref %.2fs"%(cid[:42],b,p))
walk=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\npz\LAFAN1\000065.npz'
print("=== walk1: BC %.2fs | PD=ref %.2fs ==="%(surv(walk), surv(walk,use_ref_action=True)))
