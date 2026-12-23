import sys, time, numpy as np
sys.path.insert(0, r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code")
from bvh2roxy_v3 import retarget_bvh_v3
V=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack"
p=V+r"\Data\raw\bones_seed\soma_uniform\bvh\210531\jump_and_land_heavy_001__A001.bvh"
t=time.time(); r=retarget_bvh_v3(p,"SOMA_uniform",fps_out=30.0); print("full SOMA 1463 frames ->",r["frames"],"time %.2fs"%(time.time()-t))
print("local dtype",r["local_quat"].dtype, r["local_quat"].shape)
np.savez_compressed(V+r"\Code\_bench_soma.npz",names=np.array(r["names"]),local_quat=r["local_quat"],world_quat=r["world_quat"],root_pos=r["root_pos"],fps=np.float32(r["fps"]),src_fps=np.float32(r["src_fps"] or 0), scale=np.float32(r["scale"]))
import os; print("npz bytes",os.path.getsize(V+r"\Code\_bench_soma.npz"))
