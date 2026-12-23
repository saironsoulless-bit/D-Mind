import sys; sys.path.insert(0,r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code")
import bvh2roxy_v2 as B, numpy as np
V=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack"
jobs={"CMU_02_01":("CMU_MoCap",V+r"\Data\raw\cmu\data\002\02_01.bvh"),"CMU_02_03":("CMU_MoCap",V+r"\Data\raw\cmu\data\002\02_03.bvh"),"Bandai":("BandaiNamco",r"D:\Mind\BandaiMocap\dataset\Bandai-Namco-Research-Motiondataset-1\data\dataset-1_walk_normal_001.bvh"),"SOMA":("SOMA_uniform",V+r"\Data\raw\bones_seed\soma_uniform\bvh\210531\jump_and_land_heavy_001__A001.bvh"),"run1":("LAFAN1",V+r"\Data\raw\lafan1\lafan1\run1_subject2.bvh")}
for k,(ds,p) in jobs.items():
    m=B.parse_bvh(p); pos,rot,lrot=B.fk(m); idx={n:i for i,n in enumerate(m["joints"])}; mp=B.MAP[ds]
    miss=[n for n in B.NAMES if mp.get(n) not in idx]; print(k,"missing mapping:",miss)
    T=m["n_frames"]; down=np.zeros(T,bool)
    for f in range(T):
        a=pos[f,idx[mp["Left Elbow"]]]-pos[f,idx[mp["Left Arm"]]]; b=pos[f,idx[mp["Right Elbow"]]]-pos[f,idx[mp["Right Arm"]]]
        a=a/np.linalg.norm(a); b=b/np.linalg.norm(b); down[f]=a[1]<-0.9 and b[1]<-0.9
    k0=0
    while k0<T and not down[k0]: k0+=1
    print(" ",k,"T",T,"first armdown",k0,"downfrac %.2f"%down.mean(),"down first 20:",down[:20].astype(int).tolist())
