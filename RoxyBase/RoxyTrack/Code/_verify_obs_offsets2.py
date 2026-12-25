import sys, numpy as np, json
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
cands=json.load(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stable_candidates_v2.json'))['selected_clips']
env._cache.clear(); env.set_clip(cands[0]['npz']); env.reset(frame=60)
for step in range(4):
    o=env.obs(); t=min(env.frame,env.T-1)
    rp,rv,rq=env._ref_root(t)
    hits=[off for off in range(0,216) if np.allclose(o[off:off+3],rv[:3],atol=2e-3)]
    hitsq=[off for off in range(0,216) if np.allclose(o[off:off+4],rq,atol=2e-3)]
    print('step',step,'t',t,'| rv',np.round(rv[:2],3),'| rv offsets',hits,'| rq offsets',hitsq,'| o[101:104]',np.round(o[101:104],3),'| o[209:212]',np.round(o[209:212],3))
    env.step(np.clip(env.A[min(env.frame+1,env.T-1)],env.lo,env.hi))
