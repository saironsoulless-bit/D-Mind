import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, csv
from track_env import RoxyTrackEnv
env=RoxyTrackEnv()
man=list(csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v3\dataset_manifest.csv',encoding='utf-8')))
row=[m for m in man if m['dataset']=='LAFAN1'][0]
env.set_clip(row['npz']); env.reset(frame=0)
print("after reset: ncon",env.d.ncon,"height",round(float(env.d.qpos[1]),3))
print("foot geom min y:", [round(float(env.d.geom_xpos[g][1]),3) for g in range(env.m.ngeom)][:10])
print("contacts:", [(env.m.geom(c.geom1).name, env.m.geom(c.geom2).name, round(float(c.dist),4)) for c in env.d.contact[:env.d.ncon]])
for k in range(20):
    env.step(env.A[min(env.frame,env.T-1)])
    if k<12 or k%5==0: print("step",k,"h %.3f"%env.d.qpos[1],"ncon",env.d.ncon,"maxdtheta %.3f"%np.max(np.abs(env.d.qpos[env.qadr]-env.A[min(env.frame,env.T-1)])))
