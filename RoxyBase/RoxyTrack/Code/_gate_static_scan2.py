import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, csv
from bvh2roxy_v3 import retarget_bvh_v3
from track_env import RoxyTrackEnv
man=list(csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\manifest.csv',encoding='utf-8-sig')))
env=RoxyTrackEnv()
cand=[r for r in man if r['dataset'] in ('SomaUniform','100STYLE') and ('idle' in r['clip_id'].lower())][:24]
res=[]
for i,r in enumerate(cand):
    try:
        ds='SOMA_uniform' if r['dataset']=='SomaUniform' else '100STYLE'
        out=retarget_bvh_v3(r['source_path'],ds,fps_out=30.0)
        p='_tmp_idle_%02d.npz'%i
        np.savez_compressed(p, local_quat=out['local_quat'], world_quat=out['world_quat'], world_pos=out['world_pos'], root_pos=out['root_pos'], names=np.array(out['names']))
        env._cache.clear(); env.set_clip(p); env.reset(frame=0); a=env.A[0].copy(); hs=[]
        for k in range(90):
            env.step(a); hs.append(float(env.d.qpos[1]))
        res.append((min(hs)>0.55, r['clip_id'][:52], round(min(hs),2), round(float(d_ if False else 0),2)))
    except Exception as e: res.append((False,r['clip_id'][:40]+' ERR',-1,0))
ok=[x for x in res if x[0]]
print("PASS %d / %d"%(len(ok),len(res)))
for x in res[:24]: print("  %s %-52s min %.2f"%(("OK " if x[0] else "FALL"),x[1],x[2]))
