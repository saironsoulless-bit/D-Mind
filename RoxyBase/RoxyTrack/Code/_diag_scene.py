import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, mujoco
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(); m=env.m
print("m.ngeom",m.ngeom)
r=mujoco.Renderer(m,400,320,False)
print("renderer scene.maxgeom",r.scene.maxgeom,"ngeom",r.scene.ngeom)
try:
    sc=mujoco.MjvScene(m, maxgeom=2000)
    print("MjvScene ok maxgeom",sc.maxgeom)
    r.scene=sc
    print("after assign",r.scene.maxgeom)
except Exception as e: print("ERR",type(e).__name__,e)
