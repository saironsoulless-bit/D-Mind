import sys, numpy as np, csv, json
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(); cands=json.load(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stable_candidates_v2.json'))['selected_clips']
env._cache.clear(); env.set_clip(cands[0]['npz']); env.reset(frame=60)
o=env.obs(); t=min(env.frame,env.T-1); rp,rv,rq=env._ref_root(t)
print('len',len(o),'rv',np.round(rv[:3],3),'rp',np.round(rp,3))
for off in range(0,len(o)-3):
    if np.allclose(o[off:off+3],rv[:3],atol=1e-4): print('rv offset',off)
    if np.allclose(o[off:off+3],rp,atol=1e-4): print('rp offset',off)
print('o[96:107]',np.round(o[96:107],3))
print('o[203:219]',np.round(o[203:219],3))
