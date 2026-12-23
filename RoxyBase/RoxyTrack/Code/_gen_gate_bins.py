import sys, numpy as np
sys.path.insert(0, r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code")
from bvh2roxy_v3 import retarget_bvh_v3, NAMES
V=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack"
JOBS=[("CMU_02_01_walk","CMU_MoCap",V+r"\Data\raw\cmu\data\002\02_01.bvh"),("CMU_02_03_run","CMU_MoCap",V+r"\Data\raw\cmu\data\002\02_03.bvh"),("LAFAN1_run1_subject2","LAFAN1",V+r"\Data\raw\lafan1\lafan1\run1_subject2.bvh"),("Bandai_walk_normal_001","BandaiNamco",r"D:\Mind\BandaiMocap\dataset\Bandai-Namco-Research-Motiondataset-1\data\dataset-1_walk_normal_001.bvh"),("SOMA_jump_and_land_heavy_001","SOMA_uniform",V+r"\Data\raw\bones_seed\soma_uniform\bvh\210531\jump_and_land_heavy_001__A001.bvh")]
D=V+r"\Code\unity\Assets\StreamingAssets\v2"
for cid,ds,src in JOBS:
    mf=900 if ("run1" in cid or "SOMA" in cid) else None
    r=retarget_bvh_v3(src,ds,max_frames=mf,fps_out=30.0)
    N=r["frames"]; wq=r["world_quat"].astype(np.float32); rp=r["root_pos"].astype(np.float32)
    arr=np.concatenate([wq.reshape(N,84), rp],axis=1).astype(np.float32)
    with open(D+"\\"+cid+".bin","wb") as f:
        np.array([N,21],dtype=np.int32).tofile(f); arr.tofile(f)
    np.savez_compressed(V+"\\Code\\%s_v3.npz"%cid, names=np.array(NAMES), local_quat=r["local_quat"], world_quat=wq, world_pos=r["world_pos"], root_pos=rp)
    print(cid,N,flush=True)
