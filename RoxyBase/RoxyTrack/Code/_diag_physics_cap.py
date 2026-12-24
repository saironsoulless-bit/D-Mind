import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
from roxy_model import NAMES
e=RoxyTrackEnv(); m=e.m
e.set_clip(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\npz\LAFAN1\000065.npz'); e.reset(frame=0)
# actuator force limits & kp
kp=[]; names=[]
for a in range(m.nu):
    jid=int(m.actuator_trnid[a,0]); names.append(m.joint(jid).name)
    kp.append(float(m.actuator_gainprm[a,0]))
kp=np.array(kp)
print("actuator kp range %.0f..%.0f"%(kp.min(),kp.max()))
for nm in ('Left_Foot_Y','Left_Knee_Y','Left_leg_Y','Spine_X'):
    if nm in names: print("  %s: kp %.0f, gear %.1f, range hi %.2f rad"%(nm,kp[names.index(nm)],float(m.actuator_gear[names.index(nm),0]), float(e.hi[names.index(nm)])))
# torque at max deflection
if 'Left_Foot_Y' in names:
    i=names.index('Left_Foot_Y'); iq=int(e.qadr[i])
    print("ankle max kp*err at limit: %.0f N*m"%(kp[i]*abs(e.hi[i]-e.d.qpos[iq])))
# com height, support polygon
com=e.d.subtree_com[1]; print("CoM: %s  height %.3f m, mass %.2f kg"%(np.round(com,3),com[1],float(m.body(0).mass))) if False else print("CoM",np.round(com,3),"height %.3f"%com[1])
from roxy_model import Roxy
r=Roxy()
# support: soles in rest pose: bounding box
ys=[]
for g in e._sole:
    c=e.d.geom_xpos[g]; R=e.d.geom_xmat[g].reshape(3,3); rad=m.geom_size[g,0]; hl=m.geom_size[g,1]
    ys.append((round(float(c[0]),3),round(float(c[2]),3)))
print("sole capsule centers xz:",ys)
# tipping torque needed at 10 deg lean: m g h sin
mm=96.74; g=9.81; h=com[1]
for deg in (5,10,20):
    print("  tilt %d deg -> gravity torque %.0f N*m"%(deg, mm*g*h*np.sin(np.radians(deg))))
# actual max ankle torque from kp (with qpos err up to limit) + actuator forcerange
print("actuator force range:", float(m.actuator_forcerange[:,1].max()), "(torque units if geared 1)")
# jump capability already: 1.02 m/s
