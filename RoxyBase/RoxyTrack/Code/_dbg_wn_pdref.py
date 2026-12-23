import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, json
import make_position_actuators as MP
from track_env import RoxyTrackEnv
from roxy_model import NAMES
for wn in (200, 300, 450):
    MP.main(wn=wn, zeta=1.0)
    env=RoxyTrackEnv()
    env._cache.clear(); env.set_clip(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\npz\LAFAN1\000065.npz'); env.reset(frame=0)
    bids=[env.m.body(n.replace(' ','_')).id for n in NAMES]
    mp=[]; hs=[]
    for k in range(90):
        t=min(env.frame,env.T-1); env.step(env.A[t])
        ref=np.asarray(env.clip['world_pos'][min(env.frame,env.T-1)]); cur=env.d.xpos[bids]
        mp.append(float(np.linalg.norm(cur-ref,axis=1).mean())); hs.append(float(env.d.qpos[1]))
        if env.d.qpos[1]<0.3: break
    print("wn %3d: PD-ref walk1 survived %.2f s MPJPE mean %.3f"%(wn,len(mp)/30,np.mean(mp)))
MP.main(wn=200, zeta=1.0)
