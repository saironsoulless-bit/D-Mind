import sys, os
sys.path.insert(0, r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import roxy_model
roxy_model.POS_XML=os.path.join(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code','roxy_track_v3_g1gain_sole.xml')
import numpy as np
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(); env.ensure_reflex(True,True)
m=env.m
print('nu',m.nu)
for i in range(m.nu): print(i, m.actuator(i).name)
