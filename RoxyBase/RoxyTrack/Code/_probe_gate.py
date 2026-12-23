import sys; sys.path.insert(0,r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code")
import bvh2roxy_v2 as B
files={"CMU_02_01":r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\raw\cmu\data\002\02_01.bvh","CMU_02_03":r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\raw\cmu\data\002\02_03.bvh","Bandai":r"D:\Mind\BandaiMocap\dataset\Bandai-Namco-Research-Motiondataset-1\data\dataset-1_walk_normal_001.bvh","SOMA":r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\raw\bones_seed\soma_uniform\bvh\210531\jump_and_land_heavy_001__A001.bvh"}
for k,p in files.items():
    m=B.parse_bvh(p,max_frames=2); print(k,len(m["joints"]),m["joints"][:28], "fps",m["fps"],"nf",m["n_frames"])
