import sys, json, os, numpy as np, torch
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from diag_lateral import support_info, make_env
ROOT=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'; BC=os.path.join(ROOT,'Data','bc')
env=make_env(); cands=json.load(open(os.path.join(BC,'stable_candidates_v2.json'),encoding='utf-8'))['selected_clips']
lats=[]; fwds=[]; bind_lat=0; n=0
for c in cands:
    env._cache.clear(); env.set_clip(c['npz']); T=env.T
    for f in range(0,T,5):
        env.reset(frame=f); si=support_info(env)
        if si is None: continue
        lats.append(si[1]); fwds.append(si[2]); n+=1
        if si[1] < si[2]: bind_lat+=1
lats=np.array(lats); fwds=np.array(fwds)
print('REF lateral margin: mean %.4f p10 %.4f p50 %.4f p90 %.4f | frac>0 %.2f | frac>0.02 %.2f'%(lats.mean(),np.percentile(lats,10),np.percentile(lats,50),np.percentile(lats,90),(lats>0).mean(),(lats>0.02).mean()))
print('REF fwd margin: mean %.4f | frac>0 %.2f | lateral is binding edge in %.2f of frames'%(fwds.mean(),(fwds>0).mean(),bind_lat/n))
# policy binding edge: recompute for gate_policy episodes? approximate from saved examples not stored; quick run 60 eps
from eval_ramp import load_policy
pol,_=load_policy(os.path.join(BC,'gate_policy.pt'))
bl=0; nn=0; lv=[]
for c in cands[:10]:
    env._cache.clear(); env.set_clip(c['npz']); T=env.T
    for e in range(4):
        f0=int(np.random.default_rng(e).integers(0,max(1,T-2))); env.reset(frame=f0)
        for k in range(150):
            with torch.no_grad(): a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
            env.step(np.clip(a,env.lo,env.hi)); si=support_info(env)
            if si is not None:
                nn+=1; lv.append(si[1])
                if si[1] < si[2]: bl+=1
            if env.d.qpos[1]<0.6: break
lv=np.array(lv)
print('GATE_POLICY: lateral margin mean %.4f frac>0 %.2f frac>0.02 %.2f | lateral binding %.2f of frames (n=%d)'%(lv.mean(),(lv>0).mean(),(lv>0.02).mean(),bl/nn,nn))
