import sys, json, os, numpy as np, torch
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from eval_ramp import load_policy
from diag_lateral import support_info, make_env
ROOT=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'; BC=os.path.join(ROOT,'Data','bc')
env=make_env(); cands=json.load(open(os.path.join(BC,'stable_candidates_v2.json'),encoding='utf-8'))['selected_clips']
pol,_=load_policy(os.path.join(BC,'gate_policy.pt'))
lat=[]; yaw=[]; yaw2=[]
for c in cands:
    env._cache.clear(); env.set_clip(c['npz']); T=env.T
    for e in range(10):
        f0=int(np.random.default_rng(e+50).integers(0,max(1,T-2))); env.reset(frame=f0)
        for k in range(150):
            with torch.no_grad(): a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
            env.step(np.clip(a,env.lo,env.hi)); si=support_info(env)
            if si is not None: lat.append(si[1])
            yaw.append(float(env.d.qvel[4]))
            if env.d.qpos[1]<0.6: break
lat=np.array(lat); yaw=np.array(yaw)
pen=np.maximum(0.0,-lat)
print('gate lateral margin: n=%d mean %.4f p10 %.4f p50 %.4f p90 %.4f | frac<0 %.2f'%(len(lat),lat.mean(),np.percentile(lat,10),np.percentile(lat,50),np.percentile(lat,90),(lat<0).mean()))
print('penalty raw max(0,-m): mean %.4f p90 %.4f p99 %.4f max %.3f'%(pen.mean(),np.percentile(pen,90),np.percentile(pen,99),pen.max()))
print('yaw: mean %.4f std %.4f | abs mean %.4f p90 %.4f p99 %.4f max %.3f'%(yaw.mean(),yaw.std(),np.abs(yaw).mean(),np.percentile(np.abs(yaw),90),np.percentile(np.abs(yaw),99),np.abs(yaw).max()))
print('yaw^2 mean %.4f p99 %.3f'%((yaw**2).mean(),np.percentile(yaw**2,99)))
# ref
rl=[]; ry=[]
for c in cands:
    env._cache.clear(); env.set_clip(c['npz']); T=env.T
    for f in range(0,T,5):
        env.reset(frame=f); si=support_info(env)
        if si is not None: rl.append(si[1])
        rl and None
        t=min(f,T-1); _,rv,_=env._ref_root(t)
    # reference yaw rate from ref angular vel
for c in cands[:8]:
    env._cache.clear(); env.set_clip(c['npz']); T=env.T
    for t in range(0,T,3):
        _,rv,_=env._ref_root(t); ry.append(abs(float(rv[4])))
rl=np.array(rl); ry=np.array(ry)
print('REF lateral: mean %.4f p10 %.4f | pen mean %.4f | REF yaw abs mean %.4f p90 %.4f'%(rl.mean(),np.percentile(rl,10),np.maximum(0,-rl).mean(),ry.mean(),np.percentile(ry,90)))
# candidate penalty per step for weights
for wl in (0.15,0.20):
    print('w_lat %.2f: mean penalty/step (raw m) %.4f | (normalized /0.0925) %.4f'%(wl, wl*pen.mean(), wl*pen.mean()/0.0925))
for wy in (0.02,0.05):
    print('w_yaw %.2f: mean penalty/step raw yaw^2 %.5f | normalized (yaw/0.5)^2 %.4f'%(wy, wy*(yaw**2).mean(), wy*(yaw**2).mean()/0.25))
