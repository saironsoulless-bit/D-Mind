import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, torch
from track_env import RoxyTrackEnv
from roxy_model import NAMES
from bc_train_fast import Policy
from bc_gate import load_policy
env=RoxyTrackEnv(); pol=load_policy(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\bc_policy.pt')
env.set_clip(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\npz\LAFAN1\000065.npz')
env.reset(frame=0)
bids=[env.m.body(n.replace(' ','_')).id for n in NAMES]
ref=np.asarray(env.clip['world_pos'][0]); cur=env.d.xpos[bids]
print("step0 MPJPE %.3f"%np.linalg.norm(cur-ref,axis=1).mean())
print("per bone:",[(NAMES[i],round(float(np.linalg.norm(cur[i]-ref[i])),3)) for i in range(21)][:8])
with torch.no_grad(): a=pol(torch.from_numpy(env.obs()[None])).numpy()[0]
print("policy action vs ref angle: max diff %.3f"%np.abs(a-env.A[0]).max(), "mean %.3f"%np.abs(a-env.A[0]).mean())
obs=env.obs(); print("obs nan?",not np.isfinite(obs).all(), "obs[96] height %.3f"%obs[96])
