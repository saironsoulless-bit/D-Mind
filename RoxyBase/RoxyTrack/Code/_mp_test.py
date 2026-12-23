import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
env=RoxyTrackEnv()
def run(reflex, vest=True, seconds=3.0, targets='zero'):
    env._cache.clear(); env.set_clip(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\npz\LAFAN1\000065.npz'); env.reset(frame=0)
    env.ensure_reflex(reflex, vest)
    if not reflex: env.d.qfrc_applied[:] = 0.0
    arr=[]
    for k in range(int(seconds*30)):
        a = np.zeros(48) if targets=='zero' else env.A[min(env.frame,env.T-1)]
        env.step(a)
        arr.append(float(env.d.qpos[1]))
        if env.d.qpos[1] < 0.6: break
    return len(arr)/30.0, min(arr)
print("M/P: нулевые действия, нулевые таргеты")
for rf,vest in ((False,False),(True,True),(True,False)):
    t,h=run(rf,vest); print("  reflex=%s vest=%s -> fall/stop %.2f s (min h %.2f)"%(rf,vest,t,h))
