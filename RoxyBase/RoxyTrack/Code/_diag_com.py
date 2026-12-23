import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
import reward_dm as R
env=RoxyTrackEnv(); env._cache.clear(); env.set_clip(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\npz\LAFAN1\000065.npz'); env.reset(frame=0)
print("=== 3. CoM term ===")
for k in range(20):
    env.step(env.A[0])
    if k in (0,5,10,19):
        pos,quat,tilt,fy=env.model_state(); rpos,rq,rt,rf=env.ref_state(0)
        com=env.d.subtree_com[1]; rcom=rpos.mean(0)
        com_abs=float(np.exp(-float((com-rcom)@(com-rcom))/(2*0.15**2)))
        # root-relative: сдвинуть оба на разницу рутов
        com_rel=float(np.exp(-float(((com-env.d.qpos[0:3])-(rcom-rpos[0]))@((com-env.d.qpos[0:3])-(rcom-rpos[0])))/(2*0.15**2)))
        print("  k%2d root_err %.3f com_err %.3f | CoM_term(world) %.3f | CoM_term(root-rel) %.3f"%(k,float(np.linalg.norm(env.d.qpos[0:3]-rpos[0])),float(np.linalg.norm(com-rcom)),com_abs,com_rel))
