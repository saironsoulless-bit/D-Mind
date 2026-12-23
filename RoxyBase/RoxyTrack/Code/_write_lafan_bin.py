import sys, numpy as np, json
sys.path.insert(0, r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code")
from bvh2roxy_v2 import retarget_bvh_v2
V=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack"
r=retarget_bvh_v2(V+r"\Data\raw\lafan1\lafan1\walk1_subject1.bvh","LAFAN1",max_frames=900,fps_out=30.0)
D=V+r"\Code\unity\Assets\StreamingAssets\v2"
n=r["names"]; N=r["frames"]; wq=r["world_quat"].astype(np.float32); lq=r["local_quat"].astype(np.float32); rp=r["root_pos"].astype(np.float32)
open(D+r"\lafan1_names.txt","w",encoding="utf-8").write("\n".join(n))
# WORLD quats (viewer applies to .rotation) + root pos
arr=np.concatenate([wq.reshape(N,84), rp],axis=1).astype(np.float32)
with open(D+r"\LAFAN1_walk1_subject1.bin","wb") as f:
    np.array([N,21],dtype=np.int32).tofile(f); arr.tofile(f)
np.savez_compressed(V+r"\Code\walk1_v2.npz", names=np.array(n), local_quat=lq, world_quat=wq, world_pos=r["world_pos"], root_pos=rp)
print("wrote",N)
