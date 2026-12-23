import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, mujoco, re
from track_env import RoxyTrackEnv
xml=open('roxy_track_v3.xml',encoding='utf-8').read()
for wn,zeta in ((60,1.0),(100,1.0),(150,1.0),(200,1.0),(150,1.5),(250,1.0)):
    env=RoxyTrackEnv(wn=wn,zeta=zeta); m=env.m
    def repl(mo):
        nm=mo.group(1); i=[k for k,j in enumerate(env.r.joints) if j['name']==nm][0]
        return '<position name="act_%s" joint="%s" kp="%.4f" kv="%.4f" ctrlrange="%.4f %.4f" ctrllimited="true" forcelimited="true" forcerange="%.1f %.1f"/>'%(nm,nm,env.kp[i],env.kd[i],env.r.lo[i],env.r.hi[i],-env.maxforce[i],env.maxforce[i])
    xml2=re.sub(r'<motor name="act_([A-Za-z0-9_]+)" joint="[^"]+" ctrlrange="([^"]+)"[^>]*/>', repl, xml)
    m2=mujoco.MjModel.from_xml_string(xml2); d2=mujoco.MjData(m2)
    mujoco.mj_resetData(m2,d2); mujoco.mj_forward(m2,d2); hs=[]
    for k in range(90):
        d2.ctrl[:]=0.0
        for _ in range(8): mujoco.mj_step(m2,d2)
        hs.append(float(d2.qpos[1]))
    print("wn=%3d z%.1f  h %.3f -> %.3f min %.3f maxdq %.3f"%(wn,zeta,hs[0],hs[-1],min(hs),float(np.max(np.abs(d2.qpos[env.qadr])))))
