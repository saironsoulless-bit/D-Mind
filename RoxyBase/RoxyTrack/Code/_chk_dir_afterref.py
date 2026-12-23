import sys, numpy as np
sys.path.insert(0, r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code")
import bvh2roxy_v2 as B, bvh2roxy_v3 as B3
V=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack"
JOBS={"walk1_v3":("LAFAN1",V+r"\Data\raw\lafan1\lafan1\walk1_subject1.bvh"),"CMU_02_01_walk_v3":("CMU_MoCap",V+r"\Data\raw\cmu\data\002\02_01.bvh"),"Bandai_walk_normal_001_v3":("BandaiNamco",r"D:\Mind\BandaiMocap\dataset\Bandai-Namco-Research-Motiondataset-1\data\dataset-1_walk_normal_001.bvh"),"SOMA_jump_and_land_heavy_001_v3":("SOMA_uniform",V+r"\Data\raw\bones_seed\soma_uniform\bvh\210531\jump_and_land_heavy_001__A001.bvh"),"100STYLE_Neutral_FW_v3":("100STYLE",V+r"\Data\raw\100style\100STYLE\Neutral\Neutral_FW.bvh")}
for fn,(ds,path) in JOBS.items():
    d=np.load(V+"\\Code\\"+fn+".npz",allow_pickle=True); wq=d["world_quat"].astype(float); n=[str(x) for x in d["names"]]; T=len(wq)
    errs=[]
    # compare target direction with source: recompute source directions via fk quick
    m=B.parse_bvh(path,max_frames=None); pos,rot,lrot=B.fk(m); idx={x:i for i,x in enumerate(m["joints"])}; pos[:,:,0]*=-1
    mp=B.MAP[ds]
    # need the trim offset: compute elevation again quickly
    def elev(f):
        a=pos[f,idx[mp["Left Elbow"]]]-pos[f,idx[mp["Left Arm"]]]; b=pos[f,idx[mp["Right Elbow"]]]-pos[f,idx[mp["Right Arm"]]]
        return np.degrees(np.arcsin(np.clip(-0.5*(a[1]/np.linalg.norm(a)+b[1]/np.linalg.norm(b)),-1,1)))
    k0=0; TT=pos.shape[0]
    while k0<TT and abs(elev(k0))<20: k0+=1
    if k0>=TT: k0=0
    # frame mapping for sample frames: target f -> source frame k0 + f*(src_fps/30)
    FPS=m["fps"]
    for ft in (0,T//3,2*T//3,T-1):
        fs=min(TT-1,int(round(k0+ft*FPS/30.0)))
        for b,ch in (("Left Arm","Left Elbow"),("Left leg","Left Knee"),("Left Shoulder","Left Arm")):
            sb=idx[mp[b]]; sc=idx[mp[ch]]
            ds_=pos[fs,sc]-pos[fs,sb]; ds_/=np.linalg.norm(ds_)
            ld=B.qrot(B.qconj(B3.WQ_T[b]), B3.WP_T[ch]-B3.WP_T[b]); dt=B.qrot(wq[ft,n.index(b)],ld); dt/=np.linalg.norm(dt)
            errs.append(np.degrees(np.arccos(np.clip(np.dot(ds_,dt),-1,1))))
    print("%-30s dir err mean %.1f max %.1f (T=%d k0=%d)"%(fn,np.mean(errs),np.max(errs),T,k0))
