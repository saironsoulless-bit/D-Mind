import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(); env.set_clip(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_bc' if False else r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\npz\LAFAN1\000065.npz'); env.reset(frame=0)
m=env.m
print("renderer offscreen:", m.vis.global_.offwidth, m.vis.global_.offheight)
r=env.mj.Renderer(m, 400, 320, False)
cam=env.mj.MjvCamera(); cam.type=env.mj.mjtCamera.mjCAMERA_TRACKING; cam.trackbodyid=m.body('Hips').id
cam.distance=2.4; cam.azimuth=90; cam.elevation=-10
r.update_scene(env.d, camera=cam)
img=r.render()
print("render shape",img.shape,"dtype",img.dtype)
print("RGB mean %.2f std %.2f  min %d max %d"%(img[...,:3].mean(),img[...,:3].std(),img[...,:3].min(),img[...,:3].max()))
if img.shape[-1]==4: print("alpha mean %.1f min %d max %d"%(img[...,3].mean(),img[...,3].min(),img[...,3].max()))
print("cam pos", np.round(cam.lookat,3) if hasattr(cam,'lookat') else None, "distance",cam.distance,"az",cam.azimuth,"el",cam.elevation)
# geom visibility
import collections
print("geom groups:", collections.Counter(int(m.geom_contype[i]) for i in range(m.ngeom)))
print("scene geom count", env.d.ngeom if hasattr(env.d,'ngeom') else '?', 'ncon', env.d.ncon)
print("m.vis.global_.offwidth/offheight", m.vis.global_.offwidth, m.vis.global_.offheight)
print("vis quality", m.vis.quality.offsamples, "headlight", m.vis.headlight.ambient, m.vis.headlight.diffuse, m.vis.headlight.specular)
