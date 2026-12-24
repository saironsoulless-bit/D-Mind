import os, sys, csv
import numpy as np
HERE=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,HERE)
import reward_dm as RDM
from ppo_ramp import Roll, schedule
from track_env import RoxyTrackEnv
V4=os.path.join(os.path.dirname(HERE),"Data","dataset_v4")
rows=[r for r in csv.DictReader(open(os.path.join(V4,"dataset_manifest.csv"),encoding="utf-8")) if r["dataset"]!="100STYLE"]
env=RoxyTrackEnv(); roll=Roll(env,rows,np.random.default_rng(0)); roll.adaptive=False
roll.w=dict(pose=0.65,anchor=0.02,contact=0.25,flight=0.20,root=0.15,vel=0.10,ee=0.15,com=0.10,cp=0.08)
row2=[r for r in rows if r["clip_id"].startswith("LAFAN1/walk1_subject1")][0]
env._cache.clear(); env.set_clip(row2["npz"]); env.reset(frame=0)
roll.obs=env.obs(); roll.steps=0; roll.prev_a=None; roll._prev_com=env.d.subtree_com[1].copy()
obs,rew,term,trunc,c,ncp,ncr=roll.step(env.A[0].copy())
print("keys:",sorted(c.keys()))
print("rew %.6f total %.6f anchor %.6f"%(rew,RDM.total(c),roll.w["anchor"]*float(np.mean(env.A[0]**2))))
w=roll.w
parts=dict(pose=w["pose"]*c["r_pose"], vel=w["vel"]*c["r_v"], ee=w["ee"]*c["r_ee"], com=w["com"]*c["r_com"],
           root=w["root"]*(c["r_root_pos"]+c["r_root_vel"]), cp=w["cp"]*c["r_cp"], contact=w["contact"]*c["r_contact"],
           flight=-w["flight"]*c["flight_pen"], alive=RDM.W_ALIVE*c["r_alive"], tilt=RDM.W_TILT*c["r_tilt"],
           foot=RDM.W_FOOT*c["r_foot"], jerk=-RDM.W_JERK*c["r_jerk"], anchor=-w["anchor"]*float(np.mean(env.A[0]**2)))
print("sum parts %.6f"%sum(parts.values())); print({k:round(v,5) for k,v in parts.items()})
print("total - (rew+anchor) = %.6f"%(RDM.total(c)-(rew - parts["anchor"])))
