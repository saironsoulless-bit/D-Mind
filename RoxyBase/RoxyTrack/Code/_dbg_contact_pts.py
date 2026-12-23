import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, mujoco, re
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(wn=60,zeta=1.0); m=env.m
xml=open('roxy_track_v3.xml',encoding='utf-8').read()
def repl(mo):
    nm=mo.group(1); i=[k for k,j in enumerate(env.r.joints) if j['name']==nm][0]
    return '<position name="act_%s" joint="%s" kp="%.4f" kv="%.4f" ctrlrange="%.4f %.4f" ctrllimited="true" forcelimited="true" forcerange="%.1f %.1f"/>'%(nm,nm,env.kp[i],env.kd[i],env.r.lo[i],env.r.hi[i],-env.maxforce[i],env.maxforce[i])
xml2=re.sub(r'<motor name="act_([A-Za-z0-9_]+)" joint="[^"]+" ctrlrange="([^"]+)"[^>]*/>', repl, xml)
m2=mujoco.MjModel.from_xml_string(xml2); d2=mujoco.MjData(m2)
mujoco.mj_resetData(m2,d2); mujoco.mj_forward(m2,d2)
for _ in range(8): d2.ctrl[:]=0; mujoco.mj_step(m2,d2)
print("ncon",d2.ncon)
for i in range(d2.ncon):
    c=d2.contact[i]; print("  %s-%s pos %s dist %.4f force %s"%(m2.geom(c.geom1).name,m2.geom(c.geom2).name,np.round(c.pos,3),c.dist,np.round(d2.efc_force[i*1:i*1+1] if False else c.frame[:6],2)))
print("CoM", np.round(d2.subtree_com[1],3))
print("sole geom centers/y:",[(m2.geom(g).name,np.round(d2.geom_xpos[g],3)) for g in range(1,m2.ngeom)])
