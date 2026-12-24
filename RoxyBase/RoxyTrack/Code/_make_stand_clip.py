import numpy as np
src=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\npz\LAFAN1\000065.npz'
d=dict(np.load(src,allow_pickle=True))
T=150
for k in ('local_quat','world_quat','world_pos','root_pos'):
    d[k]=np.tile(d[k][0:1],(T,)+(1,)*(d[k].ndim-1))
d['frames']=np.array(T)
out=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stand_clip.npz'
np.savez_compressed(out, **{k:v for k,v in d.items() if k in ('names','local_quat','root_pos','world_quat','world_pos','fps','src_fps','scale','frames')})
print('stand clip saved',out,'keys',list(np.load(out,allow_pickle=True).files))
