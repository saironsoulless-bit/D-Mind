import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, csv
from bvh2roxy_v3 import retarget_bvh_v3
man=list(csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\manifest.csv',encoding='utf-8-sig')))
from track_env import RoxyTrackEnv
env=RoxyTrackEnv()
cands=[r for r in man if 'idle' in r['clip_id'].lower() and (r['clip_id'].startswith('SomaUniform') or r['clip_id'].startswith('100STYLE'))]
sel=[]
seen=set()
for r in cands:
    key=r['clip_id'].split('/@')[0]
    if len(sel)>=8: break
    sel.append(r)
print("testing",len(sel),"idle clips")
for r in sel[:8]:
    try:
        out=retarget_bvh_v3(r['source_path'], {'SomaUniform':'SOMA_uniform','100STYLE':'100STYLE'}[r['dataset'].split('_')[0] if r['dataset'] not in ('100STYLE',) else '100STYLE'] if False else ('SOMA_uniform' if r['dataset']=='SomaUniform' else '100STYLE'), fps_out=30.0)
        np.savez_compressed('_tmp_idle.npz', local_quat=out['local_quat'], world_quat=out['world_quat'], world_pos=out['world_pos'], root_pos=out['root_pos'], names=np.array(out['names']))
        env.set_clip('_tmp_idle.npz'); env.reset(frame=0); a=env.A[0].copy(); hs=[]; md=0
        for k in range(90):
            env.step(a); hs.append(float(env.d.qpos[1])); md=max(md,float(np.max(np.abs(env.d.qpos[env.qadr]-a))))
        print("  %-50s T=%4d h %.3f->%.3f dth %.3f %s"%(r['clip_id'][:50],out['frames'],hs[0],hs[-1],md,"OK" if min(hs)>0.55 else "FALL"))
    except Exception as e: print("  ERR",r['clip_id'][:60],str(e)[:80])
