import sys, numpy as np
sys.path.insert(0, r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code")
from bvh2roxy_v3 import retarget_bvh_v3, NAMES
V=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack"
r=retarget_bvh_v3(V+r"\Data\raw\100style\100STYLE\Neutral\Neutral_FW.bvh","100STYLE",fps_out=30.0)
N=r["frames"]; wq=r["world_quat"].astype(np.float32); rp=r["root_pos"].astype(np.float32)
arr=np.concatenate([wq.reshape(N,84), rp],axis=1).astype(np.float32)
D=V+r"\Code\unity\Assets\StreamingAssets\v2"
with open(D+r"\100STYLE_Neutral_FW.bin","wb") as f:
    np.array([N,21],dtype=np.int32).tofile(f); arr.tofile(f)
np.savez_compressed(V+r"\Code\100STYLE_Neutral_FW_v3.npz",names=np.array(NAMES),local_quat=r["local_quat"],world_quat=wq,world_pos=r["world_pos"],root_pos=rp)
print("100style",N)
