import sys, os, json
sys.path.insert(0, r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import roxy_model
roxy_model.POS_XML=os.path.join(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code','roxy_track_v3_g1gain_sole.xml')
import numpy as np, mujoco
from track_env import RoxyTrackEnv
BC=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc'
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True)
env._cache.clear(); env.set_clip(os.path.join(BC,'stand_work_clip_15s.npz')); env.reset(frame=0)
m=env.m; d=env.d; mujoco.mj_forward(m,d)
# foot length: use capsule endpoints (geom local z axis * half-length) for one foot
pts=[]
for i in env._sole:
    nm=m.geom(i).name
    if 'Left' in nm:
        R=d.geom_xmat[i].reshape(3,3); c=d.geom_xpos[i]; hl=m.geom_size[i][1]; rad=m.geom_size[i][0]
        p1=c-R[:,2]*hl; p2=c+R[:,2]*hl
        pts += [p1,p2]
pts=np.array(pts)
print('left foot capsule endpoints y', pts[:,1].round(3))
print('left foot z range %.3f..%.3f  len %.3f'%(pts[:,2].min(), pts[:,2].max(), pts[:,2].max()-pts[:,2].min()))
print('left foot x range %.3f..%.3f'%(pts[:,0].min(), pts[:,0].max()))
# both feet centers distance (stance width)
L=np.mean([d.geom_xpos[i] for i in env._sole if 'Left' in m.geom(i).name],axis=0)
Rr=np.mean([d.geom_xpos[i] for i in env._sole if 'Right' in m.geom(i).name],axis=0)
print('stance width between foot centers: %.3f'%abs(Rr[0]-L[0]))
# skeleton top
sk=json.load(open(os.path.join(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data','roxy_skeleton.json'),encoding='utf-8'))
tops=[(k,v['worldPos'][1]) for k,v in sk.items() if isinstance(v,dict) and 'worldPos' in v and 'Camera' not in k and 'Sun' not in k]
tops.sort(key=lambda t:-t[1])
print('skel top 3:', tops[:3])
print('skel Head:', sk.get('Head',{}).get('worldPos'))
