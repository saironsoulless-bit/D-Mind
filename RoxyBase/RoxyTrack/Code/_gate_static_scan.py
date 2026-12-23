import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, csv
from bvh2roxy_v3 import retarget_bvh_v3
from track_env import RoxyTrackEnv
man=list(csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\manifest.csv',encoding='utf-8-sig')))
env=RoxyTrackEnv()
cand=[r for r in man if 'idle' in r['clip_id'].lower() or 'neutral' in r['clip_id'].lower()]
cand=[r for r in cand if r['dataset'] in ('SomaUniform','100STYLE')][:40]
res=[]
for r in cand:
    try:
        ds='SOMA_uniform' if r['dataset']=='SomaUniform' else '100STYLE'
        out=retarget_bvh_v3(r['source_path'],ds,fps_out=30.0)
        np.savez_compressed('_tmp_idle3.npz', local_quat=out['local_quat'], world_quat=out['world_quat'], world_pos=out['world_pos'], root_pos=out['root_pos'], names=np.array(out['names']))
        env.set_clip('_tmp_idle3.npz'); env.reset(frame=0); a=env.A[0].copy(); hs=[]
        for k in range(90):
            env.step(a); hs.append(float(env.d.qpos[1]))
        res.append((min(hs)>0.55, r['clip_id'][:55], round(min(hs),2)))
    except Exception as e: res.append((False,r['clip_id'][:40]+' ERR '+str(e)[:40],0))
nodes=[x for x in res if x[0]]; print("PASS %d / %d"%(len(nodes),len(res)))
for x in nodes[:10]: print("  OK",x[1])
for x in res[:10]: print("  ",x[0],x[1],x[2])
