import sys, json, numpy as np
sys.path.insert(0, r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code")
import bvh2roxy_v2 as B
V=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack"
m=B.parse_bvh(V+r"\Data\raw\lafan1\lafan1\walk1_subject1.bvh",max_frames=900)
pos,rot,lrot=B.fk(m); idx={n:i for i,n in enumerate(m["joints"])}
pos=pos.copy(); pos[...,0]*=-1; rot=rot.copy(); rot[...,1]*=-1; rot[...,2]*=-1
rest_s=pos[0]
sk=json.load(open(V+r"\Data\roxy_skeleton.json",encoding="utf-8"))
wqt={n:np.array(sk[n]["worldQuat"],float) for n in B.NAMES}; wpt={n:np.array(sk[n]["worldPos"],float) for n in B.NAMES}
par=B.PARENTS; mp=B.MAP["LAFAN1"]; qmul=B.qmul; qconj=B.qconj; qrot=B.qrot
child={}
for b in B.NAMES:
    for c in B.NAMES:
        if par.get(c)==b: child[b]=c; break
def frame(v,ref):
    v=v/np.linalg.norm(v); u=np.array(ref,float); u=u-v*np.dot(u,v)
    if np.linalg.norm(u)<1e-6: u=np.array([1.,0,0])-v*v[0]
    u/=np.linalg.norm(u); w=np.cross(v,u); return np.stack([v,u,w],axis=1)
Cq={}; Rstore={}
for b in B.NAMES:
    sb=idx[mp[b]]
    if b=="Hips":
        lat_s=rest_s[idx[mp["Left leg"]]]-rest_s[idx[mp["Right leg"]]]; up_s=rest_s[idx[mp["Spine"]]]-rest_s[idx[mp["Hips"]]]
        lat_t=wpt["Left leg"]-wpt["Right leg"]; up_t=wpt["Spine"]-wpt["Hips"]
        Fs=frame(lat_s, up_s); Ft=frame(lat_t, up_t)
    else:
        tc=child.get(b)
        if tc is None:
            p=par[b]; vs=rest_s[sb]-rest_s[idx[mp[p]]]; vt=wpt[b]-wpt[p]
        else:
            vs=rest_s[idx[mp[tc]]]-rest_s[sb]; vt=wpt[tc]-wpt[b]
        ref=np.array([0,1.,0.]) if abs(vs[1]/np.linalg.norm(vs))<0.7 else np.array([0,0,1.])
        reft=np.array([0,1.,0.]) if abs(vt[1]/np.linalg.norm(vt))<0.7 else np.array([0,0,1.])
        Fs=frame(vs,ref); Ft=frame(vt,reft)
    R2=Fs@Ft.T
    Rstore[b]=R2
    Cq[b]=qmul(qmul(qconj(rot[0,sb]), B.matrix_to_quat(R2)), wqt[b])
wq={b:qmul(rot[:,idx[mp[b]]], np.broadcast_to(Cq[b],(900,4))) for b in B.NAMES}
arm_w=B.load_roxy()[3]
loc={}
for b in B.NAMES:
    p=par[b]; loc[b]=qmul(qconj(wq[p]),wq[b]) if p else qmul(qconj(arm_w),wq[b])
for f in (0,450,899):
    for b,ch in (("Left Arm","Left Elbow"),("Right Arm","Right Elbow"),("Left leg","Left Knee"),("Right leg","Right Knee"),("Left Shoulder","Left Arm")):
        ld=qrot(qconj(wqt[b]), wpt[ch]-wpt[b]); dv=qrot(wq[b][f], ld); dv/=np.linalg.norm(dv)
        sb=idx[mp[b]]; sc=idx[mp[ch]]; sdir=(pos[f,sc]-pos[f,sb]); sdir/=np.linalg.norm(sdir)
        print("f%d %-12s tgt %s src %s"%(f,b,np.round(dv,2),np.round(sdir,2)))
for f in (0,450,899):
    ld=qrot(qconj(wqt["Hips"]), wpt["Spine"]-wpt["Hips"]); dv=qrot(wq["Hips"][f],ld); dv/=np.linalg.norm(dv)
    su=pos[f,idx[mp["Spine"]]]-pos[f,idx[mp["Hips"]]]; su/=np.linalg.norm(su)
    print("f%d Hips up tgt %s src %s"%(f,np.round(dv,2),np.round(su,2)))
np.savez_compressed(V+r"\Code\_tnorm_test.npz", **{k:np.asarray(v) for k,v in loc.items()})
