import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(); m=env.m
env.set_clip(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\npz\LAFAN1\000065.npz'); env.reset(frame=0)
print("maxgeom before", m.vis.global_.maxgeom)
print("ngeom", m.ngeom)
# fix maxgeom
m.vis.global_.maxgeom = max(m.vis.global_.maxgeom, 2000)
r=env.mj.Renderer(m, 400, 320, False)
cam=env.mj.MjvCamera(); cam.type=env.mj.mjtCamera.mjCAMERA_TRACKING; cam.trackbodyid=m.body('Hips').id
cam.distance=2.4; cam.azimuth=90; cam.elevation=-10
r.update_scene(env.d, camera=cam)
img=r.render()
print("after maxgeom: mean %.2f std %.2f max %d"%(img[...,:3].mean(),img[...,:3].std(),img[...,:3].max()))
