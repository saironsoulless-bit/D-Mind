import csv, random, sys, time, numpy as np
sys.path.insert(0, r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code")
from bvh2roxy_v3 import retarget_bvh_v3
V=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack"
M={"LAFAN1":"LAFAN1","CMU_MoCap":"CMU_MoCap","BandaiNamco":"BandaiNamco","SomaUniform":"SOMA_uniform","100STYLE":"100STYLE"}
rows=[r for r in csv.DictReader(open(V+r"\Data\manifest.csv",encoding="utf-8-sig")) if r["dataset"] in M]
random.seed(1); bad=[]; t0=time.time(); n=0; frames=0
for ds in M:
    pool=[r for r in rows if r["dataset"]==ds]; pick=random.sample(pool,min(6,len(pool)))
    for r in pick:
        try:
            out=retarget_bvh_v3(r["source_path"],M[ds])
            a=out["local_quat"]; b=out["root_pos"]
            if not (a.shape[1]==21 and a.shape[2]==4 and a.shape[0]==out["frames"] and not np.isnan(a).any() and not np.isnan(b).any()): bad.append((r["clip_id"],"bad arrays"))
            n+=1; frames+=out["frames"]
        except Exception as e:
            bad.append((r["clip_id"],str(e)[:120]))
print("sample",n,"failures",len(bad),"outframes",frames,"time %.1fs"%(time.time()-t0))
for b in bad[:12]: print("FAIL",b)
