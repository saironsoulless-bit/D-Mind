import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, csv, json
from bvh2roxy_v3 import retarget_bvh_v3
man=list(csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\manifest.csv',encoding='utf-8-sig')))
r=[x for x in man if x['clip_id']=='SomaUniform/220705/Idle_Left_001/A017'][0]
out=retarget_bvh_v3(r['source_path'],'SOMA_uniform',fps_out=30.0)
np.savez_compressed('_tmp_idle2.npz', local_quat=out['local_quat'], world_quat=out['world_quat'], world_pos=out['world_pos'], root_pos=out['root_pos'], names=np.array(out['names']))
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(); env.set_clip('_tmp_idle2.npz'); env.reset(frame=0)
d=env.d; m=env.m
print("after reset h %.3f ncon %d"%(d.qpos[1],d.ncon))
lo=[]
for g in env._sole:
    c=d.geom_xpos[g]; R=d.geom_xmat[g].reshape(3,3); rad=m.geom_size[g,0]; hl=m.geom_size[g,1]
    ay=R[1,2]; p=c-np.array([0,rad,0])-R[:,2]*hl*np.sign(ay); lo.append((m.geom(g).name,round(float(p[0]),3),round(float(p[2]),3),round(float(p[1]),4)))
print("com",np.round(d.subtree_com[1],3))
for x in lo: print("  ",x)
