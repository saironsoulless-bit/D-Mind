import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, csv, torch
from track_env import RoxyTrackEnv, bad_clip_ids
from roxy_model import NAMES
from ppo_track2 import Critic, torso_up_y, ET_IDX
from bc_train_fast import Policy
V4=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4'
ck=torch.load(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\ppo_v8.pt',weights_only=False)
pol=Policy(ck['obs_dim'],ck['act_dim'],ck['hidden'])
sd={k:v for k,v in ck['state_dict'].items() if k!='log_std'}; pol.load_state_dict(sd); pol.eval()
env=RoxyTrackEnv(); bad=bad_clip_ids()
rows=[r for r in csv.DictReader(open(V4+r'\dataset_manifest.csv',encoding='utf-8')) if r['dataset']!='100STYLE' and r['split']=='train' and r['clip_id'] not in bad]
rng=np.random.default_rng(0); reasons={}
for ep in range(60):
    r=rows[int(rng.integers(0,len(rows)))]; env._cache.clear(); env.set_clip(r['npz'])
    env.reset(frame=int(rng.integers(0,max(1,env.T-2))))
    for k in range(150):
        with torch.no_grad(): a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a,env.lo,env.hi))
        t=min(env.frame,env.T-1)
        pos,quat,tilt,fy=env.model_state(); rpos,rq,rt,rf=env.ref_state(t)
        d=float(np.linalg.norm(pos-rpos,axis=1)[ET_IDX].mean()); mp=float(np.linalg.norm(pos-rpos,axis=1).mean())
        up=float(torso_up_y(quat)); h=float(env.d.qpos[1])
        rs=[]
        if d>0.5: rs.append('link>0.5')
        if up<0.8: rs.append('tilt<0.8')
        if h<0.6: rs.append('h<0.6')
        if mp>0.8: rs.append('mpjpe>0.8')
        if rs:
            key='+'.join(rs); reasons[key]=reasons.get(key,0)+1; break
    else:
        reasons['timeout']=reasons.get('timeout',0)+1
print("ET reasons over 60 episodes:")
for k,v in sorted(reasons.items(),key=lambda kv:-kv[1]): print("  %-24s %d"%(k,v))
