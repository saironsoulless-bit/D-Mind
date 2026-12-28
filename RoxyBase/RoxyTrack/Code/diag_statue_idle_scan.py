import sys, os, json, glob
HERE=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,HERE)
import roxy_model
roxy_model.POS_XML=os.path.join(HERE,'roxy_track_v3_g1gain_sole.xml')
import numpy as np, torch
import eval_idle as EV
from track_env import RoxyTrackEnv
from eval_vel import load_pol
BC=os.path.join(os.path.dirname(HERE),'Data','bc')
def pitch(env):
    h=env.d.xpos[env._bids[0]]; c=env.d.xpos[env._bids[2]]; v=c-h
    return float(np.degrees(np.arctan2(v[2],v[1])))
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
env._ensure_ref()
cands=['distill_policy.pt','distill_policy_ck100k.pt','distill_policy_ck150k.pt','distill_policy_ck200k.pt','gate_policy.pt','gate_policy_ck100k.pt','gate_policy_ck200k.pt',
 'ppo_ft.pt','ppo_ft_ck100k.pt','ppo_walkonly.pt','ppo_walkonly_ck100k.pt','ppo_idle.pt','ppo_idle_ck100k.pt','ppo_idle_ck200k.pt','ppo_idle_ck301k.pt',
 'ppo_vel_g1gain_ck301k.pt','ppo_vel_g1gain.pt','ppo_vel_g1gain_stand.pt','ppo_vel_g1gain_stand_ck200k.pt','ppo_vel_g1gain_gait.pt',
 'ppo_vel_shape_2b.pt','ppo_vel_shape_2d.pt','ppo_vel_shape_2e.pt','ppo_vel_shape_2e_ck200k.pt','ppo_vel_shape.pt']
cands=[c for c in cands if os.path.exists(os.path.join(BC,c))]
print('n candidates',len(cands))
res=[]
for nm in cands:
    try:
        pol,ck=load_pol(os.path.join(BC,nm))
        env._cache.clear(); env.set_clip(EV.IDLE_NPZ); env.reset(frame=0)
        ps=[]; mp=[]
        for k in range(env.T-1):
            with torch.no_grad(): a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
            env.step(np.clip(a,env.lo,env.hi)); ps.append(pitch(env))
            ppos,_,_,_=env.model_state(); rpos,_,_,_=env.ref_state(min(env.frame,env.T-1)); mp.append(float(np.linalg.norm(ppos-rpos,axis=1).mean()))
            if env.d.qpos[1]<0.6: break
        ps=np.array(ps)
        q=dict(ckpt=nm,n=len(ps),mpjpe=round(float(np.mean(mp)),4),pitch_rng=round(float(np.ptp(ps)),2),std=round(float(ps.std()),3),
               per_sec=[round(float(ps[i:i+30].std()),3) for i in range(0,min(len(ps),360),30)])
        res.append(q); print('%-28s n=%3d mpjpe %.3f rng %.2f | %s'%(nm,q['n'],q['mpjpe'],q['pitch_rng'],q['per_sec']))
    except Exception as e:
        print('ERR',nm,str(e)[:100])
json.dump(res, open(os.path.join(BC,'diag_statue_idle_scan.json'),'w'), indent=1)
res2=sorted([r for r in res if r['n']>=330], key=lambda r:r['pitch_rng'])
print('--- lowest sway full-length ---')
for r in res2[:8]: print(r['ckpt'], r['mpjpe'], r['pitch_rng'], r['std'])
