import sys, numpy as np, torch, csv, json
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
cands=json.load(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stable_candidates_v2.json'))['selected_clips']
def obs_speed(env):
    # obs[209:212] = rv1[:3] per _ref_root (after 147+48+3+13? verify against env._ref_root)
    t=min(env.frame, env.T-1); _,rv,_=env._ref_root(t); return float(np.linalg.norm(rv[:2]))
# find offset of rv1 in obs by comparing env.obs() to _ref_root
env._cache.clear(); env.set_clip(cands[0]['npz']); env.reset(frame=60)
o=env.obs(); t=min(env.frame,env.T-1); rp,rv,_=env._ref_root(t)
print('obs len',len(o)); 
for off in range(len(o)-6):
    if np.allclose(o[off:off+3], rv[:3], atol=1e-4): print('rv1 found at offset',off,'value',rv[:3])
allsp=[]
for c in cands[:6]:
    env._cache.clear(); env.set_clip(c['npz'])
    sp=[float(np.linalg.norm(env._ref_root(t)[1][:2])) for t in range(env.T)]
    allsp.append(np.array(sp))
allsp=np.concatenate(allsp)
for thr in (0.02,0.03,0.04,0.075):
    g=np.clip(allsp/thr,0,1); print('thr %.3f walk gate mean %.3f frac>.9 %.2f frac<.1 %.2f'%(thr,g.mean(),(g>.9).mean(),(g<.1).mean()))
