import sys, numpy as np
sys.path.insert(0, r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code")
import bvh2roxy_v2 as B, bvh2roxy_v3 as B3
V=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack"
m=B.parse_bvh(V+r"\Data\raw\100style\100STYLE\Neutral\Neutral_FW.bvh"); pos,rot,lrot=B.fk(m); idx={x:i for i,x in enumerate(m["joints"])}
d=np.load(V+r"\Code\100STYLE_Neutral_FW_v3.npz",allow_pickle=True); lq=d["local_quat"].astype(float); n=[str(x) for x in d["names"]]
mp=B.MAP["100STYLE"]; par=B3.PARENTS
def ang(q): return float(np.degrees(2*np.arccos(np.clip(abs(q[3]),-1,1))))
f=1000
for b in n:
    p=par[b]; rl=lq[0,n.index(b)]   # подожди: local_quat[0] это уже R*rest? см. ниже
    print("%-14s"%b,end='')
print()
# локальный rest таргета из WQ_T: rest_local = conj(parent_world)*world ; для Hips conj(ARM_W)*WQ_T
restl={}
for b in n:
    p=par[b]; wq0=B3.WQ_T[b]
    if p is None: restl[b]=B.qmul(B.qconj(B3.ARM_W),wq0)
    else: restl[b]=B.qmul(B.qconj(B3.WQ_T[p]),wq0)
rows=[]
for b in n:
    j=n.index(b); sb=idx[mp[b]]
    sd=B.qmul(lrot[f,sb],B.qconj(lrot[0,sb]))
    td=B.qmul(B.qmul(B.qconj(restl[b]),lq[f,j]),restl[b])  # conjugation variant? use inv(rest)*local
    td2=B.qmul(B.qconj(restl[b]),B.qmul(lq[f,j],B.qconj(restl[b])))
    rows.append((b,ang(sd),ang(B.qmul(B.qconj(restl[b]),lq[f,j]))))
for b,a1,a2 in rows: print("%-14s src %.1f tgt(inv(rest)*loc) %.1f"%(b,a1,a2))
