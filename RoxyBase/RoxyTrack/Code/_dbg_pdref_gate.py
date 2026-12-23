import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
from roxy_model import NAMES
env=RoxyTrackEnv()
for tag,p in (("walk1",r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\npz\LAFAN1\000065.npz'),
              ("CMU 02_01",r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\npz\CMU_MoCap\000014.npz')):
    env._cache.clear(); env.set_clip(p); env.reset(frame=0)
    bids=[env.m.body(n.replace(' ','_')).id for n in NAMES]
    mp=[]; hs=[]
    for k in range(60):
        t=min(env.frame,env.T-1); env.step(env.A[t])
        ref=np.asarray(env.clip['world_pos'][min(env.frame,env.T-1)]); cur=env.d.xpos[bids]
        mp.append(float(np.linalg.norm(cur-ref,axis=1).mean())); hs.append(float(env.d.qpos[1]))
        if env.d.qpos[1]<0.3: break
    print("%-10s PD-ref: survived %.2f s MPJPE mean %.3f (fall=%s)"%(tag,len(mp)/30,np.mean(mp),min(hs)<0.3))
