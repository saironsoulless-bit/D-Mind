import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, csv
from bvh2roxy_v3 import retarget_bvh_v3
man=list(csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\manifest.csv',encoding='utf-8-sig')))
cid='SomaUniform/221125/neutral_idle_loop_001/A073'
row=[r for r in man if r['clip_id']==cid][0]
print(row['source_path'], row['dataset'])
r=retarget_bvh_v3(row['source_path'],'SOMA_uniform',fps_out=30.0)
np.savez_compressed('_idle_flat.npz', names=np.array(r['names']), local_quat=r['local_quat'], world_quat=r['world_quat'], world_pos=r['world_pos'], root_pos=r['root_pos'])
print("frames",r['frames'])
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(); env.set_clip('_idle_flat.npz'); env.reset(frame=0); a=env.A[0].copy(); hs=[]; md=0
for k in range(90):
    env.step(a); hs.append(float(env.d.qpos[1])); md=max(md,float(np.max(np.abs(env.d.qpos[env.qadr]-a))))
print("idle flattened: h %.3f->%.3f min %.3f dth %.3f %s"%(hs[0],hs[-1],min(hs),md,"OK" if min(hs)>0.55 else "FALL"))
