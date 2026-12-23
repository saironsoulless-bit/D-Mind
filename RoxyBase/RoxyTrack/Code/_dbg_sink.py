import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, csv
from track_env import RoxyTrackEnv
man=list(csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v3\dataset_manifest.csv',encoding='utf-8')))
row=[m for m in man if m['dataset']=='LAFAN1'][0]
env=RoxyTrackEnv(wn=60,zeta=1.0); env.set_clip(row['npz']); env.reset(frame=0); a=env.A[0].copy()
print("t0: h %.3f ncon %d"%(env.d.qpos[1],env.d.ncon))
for k in range(90):
    env.step(a)
    if k in (0,1,2,3,5,10,20,40,60,89):
        dq=env.d.qpos[env.qadr]-a; j=np.argsort(-np.abs(dq))[:4]
        print("k%2d h %.3f ncon %d  top|dq|: %s"%(k,env.d.qpos[1],env.d.ncon, [(env.r.joints[i]['name'],round(float(dq[i]),3)) for i in j]))
print("contacts:", [(env.m.geom(c.geom1).name, env.m.geom(c.geom2).name, round(float(c.dist),4)) for c in env.d.contact[:env.d.ncon]])
print("foot/ toe body y:", {n: round(float(env.d.xpos[env.m.body(n.replace(' ','_')).id][1]),3) for n in ('Left Foot','Right Foot','Left Toe','Right Toe')})
print("hips pos", np.round(env.d.qpos[:3],3), "quat", np.round(env.d.qpos[3:7],3))
print("ref hips", np.round(env.Q[0,:3],3), np.round(env.Q[0,3:7],3))
