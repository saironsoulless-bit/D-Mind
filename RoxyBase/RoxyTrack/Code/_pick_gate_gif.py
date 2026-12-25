import sys, json, os, numpy as np, torch
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from eval_ramp import load_policy, run_episode
from eval_idle import run_idle_episode, IDLE_NPZ
ROOT=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'; BC=os.path.join(ROOT,'Data','bc')
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
qw=np.load(os.path.join(BC,'q_rest_work.npy')).astype(np.float32)
bc,_=load_policy(os.path.join(BC,'bc_policy.pt'))
THR=0.3
class GateWork:
    def __init__(self, pol, thr): self.pol=pol; self.thr=thr
    def __call__(self, x):
        with torch.no_grad():
            o=x.numpy()[0]; v=o[209:212]; sp=float(np.linalg.norm(v[[0,2]])); g=float(np.clip(sp/self.thr,0,1))
            return g*self.pol(x) + (1.0-g)*torch.as_tensor(qw)[None]
pol=GateWork(bc,THR)
cands=json.load(open(os.path.join(BC,'stable_candidates_v2.json'),encoding='utf-8'))['selected_clips']
cls=json.load(open(os.path.join(BC,'candidates_v3_classified.json'),encoding='utf-8'))
disp={c['clip_id'] for c in cls['clips'] if c['class_win']=='displacement'}
disp=[c for c in cands if c['clip_id'] in disp]
rng=np.random.default_rng(5); rows=[]
for c in disp:
    env._cache.clear(); env.set_clip(c['npz']); T=env.T
    for e in range(12):
        f0=int(rng.integers(0,max(1,T-2))); x=run_episode(env,pol,c['npz'],f0)
        rows.append(dict(clip=c['clip_id'],f0=f0,surv=x['surv_s'],mp=x['mpjpe'],walk=x['walk_ok'],gait=x.get('gait_cycle',False),dx=x['root_disp'],rdx=x['ref_disp'],ratio=x['ref_frac']))
W=sorted([x for x in rows if x['walk'] and x['rdx']>=0.2], key=lambda x:-x['surv'])
L=sorted([x for x in rows if x['surv']>=1.5 and x['rdx']>=0.2], key=lambda x:x['surv'])
print('walk_ok(moving)',len(W),'long_moving',len(L),'n',len(rows))
print('BEST',W[0] if W else None); print('MED',L[len(L)//2] if L else None)
# idle
ordr=[]
for e in range(50):
    f0=0 if e==0 else int(np.random.default_rng(7+e).integers(0,360))
    x=run_idle_episode(env,pol,frame0=f0); x['f0']=f0; ordr.append(x)
ordr.sort(key=lambda x:x['surv_s'])
print('IDLE best',ordr[-1]['f0'],ordr[-1]['surv_s'],ordr[-1]['mpjpe']); print('IDLE med',ordr[len(ordr)//2]['f0'],ordr[len(ordr)//2]['surv_s'],ordr[len(ordr)//2]['mpjpe'])
json.dump(dict(threshold=THR,best_walk=W[0] if W else None,med_walk=L[len(L)//2] if L else None,best_idle=ordr[-1],med_idle=ordr[len(ordr)//2]),open(os.path.join(BC,'gif_gate_pick.json'),'w'),indent=1)
