import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, csv, json
from roxy_model import Roxy, NAMES
r=Roxy()
rows=list(csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\dataset_manifest.csv',encoding='utf-8')))
res=json.load(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\ik_gate_v3.json'))['clips']
bad=[x for x in res if x.get('pos_p95',0)>=0.05][:25]
rng=np.random.default_rng(0)
acc={n:[] for n in NAMES}
for x in bad:
    row=[z for z in rows if z['clip_id']==x['clip_id']][0]
    d=np.load(row['npz'],allow_pickle=True); Q,A=r.qpos_seq(d); wp=np.asarray(d['world_pos'],float)
    b=[r.m.body(n.replace(' ','_')).id for n in NAMES]
    for f in rng.integers(0,len(Q),8):
        r.d.qpos[:]=Q[int(f)]; r.mj.mj_forward(r.m,r.d)
        dist=np.linalg.norm(r.d.xpos[b]-wp[int(f)],axis=1)
        for i,n in enumerate(NAMES): acc[n].append(dist[i])
print("per-bone pos err (p95) на bad-клипах:")
for n in NAMES:
    e=np.array(acc[n]); print("  %-14s p95 %.3f max %.3f"%(n,np.percentile(e,95),e.max()))
