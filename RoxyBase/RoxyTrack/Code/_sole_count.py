import sys, os
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, mujoco
for x in ('roxy_track_v3_g1gain.xml','roxy_track_v3_g1gain_sole.xml'):
    m=mujoco.MjModel.from_xml_path(os.path.join(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code',x)); d=mujoco.MjData(m)
    print(x,'ngeom',m.ngeom,'sole geoms',sum(1 for i in range(m.ngeom) if m.geom(i).name.startswith('sole_')))
