import sys, json
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, torch
from track_env import RoxyTrackEnv
from ppo_track2 import Policy
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
m=env.m; fid=m.geom('floor').id
cands=json.load(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stable_candidates_v2.json'))['selected_clips']
ck=torch.load(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\ppo_walk_ck1200k.pt',weights_only=False)
pol=Policy(ck['obs_dim'],ck['act_dim'],ck['hidden']); pol.load_state_dict({k:v for k,v in ck['state_dict'].items() if k!='log_std'}); pol.eval()
for c in cands:
    if 'A024' in c['clip_id'] or 'A235' in c['clip_id']:
        env._cache.clear(); env.set_clip(c['npz']); env.reset(frame=0)
        heights=[]; real=[]; proxy=[]
        for k in range(60):
            with torch.no_grad(): a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
            env.step(np.clip(a,env.lo,env.hi))
            ys=env._sole_heights(env.d); heights.append(ys.copy())
            rn=0
            for i in range(env.d.ncon):
                g1=int(env.d.contact[i].geom1); g2=int(env.d.contact[i].geom2)
                n1=m.geom(g1).name; n2=m.geom(g2).name
                if n1=='floor' or n2=='floor': rn+=1
            real.append(rn); proxy.append(env.policy_ncon())
            if env.d.qpos[1]<0.6: break
        H=np.array(heights)
        print("%-12s %-24s frames %d | proxy mean %.2f real-sole-floor mean %.2f"%(c['dataset'],c['clip_id'][-24:],len(proxy),np.mean(proxy),np.mean(real)))
        print("   mean height per capsule (mm):", np.round(H.mean(0)*1000,1))
        print("   frac frames each capsule <5mm:", np.round((H<0.005).mean(0),2))
