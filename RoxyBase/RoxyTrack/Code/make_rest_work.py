import sys, json, csv
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
env=RoxyTrackEnv()
man=list(csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\dataset_manifest.csv',encoding='utf-8',errors='replace')))
row=[x for x in man if x['clip_id']=='SomaUniform/221125/neutral_idle_loop_001/A073'][0]
d=dict(np.load(row['npz'],allow_pickle=True))
print("keys",list(d.keys())[:12], "T",len(d['root_pos']))
T=150; f0=0
out={}
for k in ('names','fps','src_fps','scale'):
    if k in d: out[k]=d[k]
for k in ('local_quat','world_quat','world_pos','root_pos'):
    out[k]=np.tile(np.asarray(d[k])[f0:f0+1],(T,)+(1,)*(np.asarray(d[k]).ndim-1))
out['frames']=np.array(T)
p=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stand_work_clip.npz'
np.savez_compressed(p, **out)
env._cache.clear(); env.set_clip(p); env.reset(frame=0)
print("stand_work clip saved:",p,"h %.3f"%env.d.qpos[1],"ncon",env.policy_ncon(),"margin %.3f"%env.ref_margin(0))
q=env.d.qpos[env.qadr].copy()
np.save(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\q_rest_work.npy', q)
print("q_rest_work saved, shape",q.shape,"mean|q-qpos0| %.3f"%(np.abs(q-env.m.qpos0[env.qadr]).mean()))
