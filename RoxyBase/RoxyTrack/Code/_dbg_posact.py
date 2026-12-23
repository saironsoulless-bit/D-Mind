import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, mujoco, re
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(wn=60,zeta=1.0); m=env.m
xml=open('roxy_track_v3.xml',encoding='utf-8').read()
# convert motors to position actuators with kp/kv
def repl(mo):
    nm=mo.group(1); cr=mo.group(2)
    i=[k for k,j in enumerate(env.r.joints) if j['name']==nm][0]
    lo,hi=env.r.lo[i],env.r.hi[i]
    return '<position name="act_%s" joint="%s" kp="%.4f" kv="%.4f" ctrlrange="%.4f %.4f" ctrllimited="true" forcelimited="true" forcerange="%.1f %.1f"/>'%(nm,nm,env.kp[i],env.kd[i],lo,hi,-env.maxforce[i],env.maxforce[i])
xml2=re.sub(r'<motor name="act_([A-Za-z0-9_]+)" joint="[^"]+" ctrlrange="([^"]+)"[^>]*/>', repl, xml)
print("motors left:",xml2.count('<motor'))
m2=mujoco.MjModel.from_xml_string(xml2); d2=mujoco.MjData(m2)
print("nu",m2.nu,"actuator types",m2.actuator_gaintype[:2])
mujoco.mj_resetData(m2,d2); mujoco.mj_forward(m2,d2)
print("ncon",d2.ncon,"h",round(float(d2.qpos[1]),3))
for k in range(90):
    d2.ctrl[:]=0.0
    for _ in range(8):
        mujoco.mj_step(m2,d2)
    if k in (0,10,30,60,89): print("k%2d h %.3f ncon %d maxdq %.3f"%(k,d2.qpos[1],d2.ncon,float(np.max(np.abs(d2.qpos[env.qadr])))))
