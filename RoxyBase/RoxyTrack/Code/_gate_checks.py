import sys, numpy as np
sys.path.insert(0, r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code")
import bvh2roxy_v3 as B3
V=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack"
JOBS={"CMU_02_01_walk":("CMU_MoCap",V+r"\Data\raw\cmu\data\002\02_01.bvh",None),"CMU_02_03_run":("CMU_MoCap",V+r"\Data\raw\cmu\data\002\02_03.bvh",None),"LAFAN1_run1_subject2":("LAFAN1",V+r"\Data\raw\lafan1\lafan1\run1_subject2.bvh",900),"Bandai_walk_normal_001":("BandaiNamco",r"D:\Mind\BandaiMocap\dataset\Bandai-Namco-Research-Motiondataset-1\data\dataset-1_walk_normal_001.bvh",None),"SOMA_jump_and_land_heavy_001":("SOMA_uniform",V+r"\Data\raw\bones_seed\soma_uniform\bvh\210531\jump_and_land_heavy_001__A001.bvh",900)}
def twist_delta(q, q0):
    d=B3.qmul(q, np.broadcast_to(B3.qconj(q0),(len(q),4)))
    if d[...,3].min()<0: d=d*np.where(d[...,3:4]<0,-1,1)
    return np.degrees(np.unwrap(2*np.arctan2(d[...,1],d[...,3])))
for cid,(ds,src,mf) in JOBS.items():
    d=np.load(V+"\\Code\\%s_v3.npz"%cid,allow_pickle=True); wq=d["world_quat"].astype(float); wp=d["world_pos"].astype(float); n=[str(x) for x in d["names"]]; T=len(wq)
    h=twist_delta(wq[:,0],wq[0,0]); ft=twist_delta(wq[:,n.index("Left Foot")],wq[0,n.index("Left Foot")])
    print("%s T=%d  HUD yaw: f0 %.1f/%.1f  mid(%d) %.1f/%.1f  end %.1f/%.1f"%(cid,T,h[0],ft[0],T//2,h[T//2],ft[T//2],h[-1],ft[-1]))
    # pose sanity
    tilt=np.degrees(np.arccos(np.clip((wp[:,4]-wp[:,0])[:,1]/np.linalg.norm(wp[:,4]-wp[:,0],axis=1),-1,1)))
    print("   tilt min/mean/max %.1f/%.1f/%.1f   foot y min %.2f %.2f   hand y mean %.2f %.2f"%(tilt.min(),tilt.mean(),tilt.max(),wp[:,15,1].min(),wp[:,19,1].min(),wp[:,8,1].mean(),wp[:,12,1].mean()))
