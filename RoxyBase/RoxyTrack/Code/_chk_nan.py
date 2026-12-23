import sys, numpy as np, warnings
sys.path.insert(0, r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code")
warnings.simplefilter("error", RuntimeWarning)
import bvh2roxy_v3 as B3
V=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack"
files={"CMU_02_01_walk":("CMU_MoCap",V+r"\Data\raw\cmu\data\002\02_01.bvh"),"CMU_02_03_run":("CMU_MoCap",V+r"\Data\raw\cmu\data\002\02_03.bvh"),"LAFAN1_run1_subject2":("LAFAN1",V+r"\Data\raw\lafan1\lafan1\run1_subject2.bvh"),"Bandai_walk_normal_001":("BandaiNamco",r"D:\Mind\BandaiMocap\dataset\Bandai-Namco-Research-Motiondataset-1\data\dataset-1_walk_normal_001.bvh"),"SOMA_jump_and_land_heavy_001":("SOMA_uniform",V+r"\Data\raw\bones_seed\soma_uniform\bvh\210531\jump_and_land_heavy_001__A001.bvh"),"walk1":("LAFAN1",V+r"\Data\raw\lafan1\lafan1\walk1_subject1.bvh")}
for k,(ds,p) in files.items():
    d=np.load(V+("\\Code\\walk1_v3.npz" if k=="walk1" else "\\Code\\%s_v3.npz"%k),allow_pickle=True) if False else None
try:
    r=B3.retarget_bvh_v3(files["SOMA_jump_and_land_heavy_001"][1],files["SOMA_jump_and_land_heavy_001"][0],max_frames=900,fps_out=30.0)
    print("SOMA nan?", np.isnan(r["world_quat"]).any(), np.isnan(r["world_pos"]).any())
except RuntimeWarning as e:
    import traceback; traceback.print_exc()
