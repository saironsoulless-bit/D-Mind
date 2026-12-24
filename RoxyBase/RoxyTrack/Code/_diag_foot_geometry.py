import sys, numpy as np, torch
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from eval_ramp import load_policy
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
m=env.m; SW=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stand_work_clip.npz'
print("joints:",[j['name'] for j in env.r.joints][:12],"... n=",env.nu)
print("sole geoms:",[m.geom(g).name for g in env._sole])
for g in env._sole:
    print("  %-12s size=%s type=%d pos=%s"%(m.geom(g).name,np.round(m.geom_size[g],4),m.geom_type[g],np.round(m.geom_pos[g],3)))
# capsule longitudinal size
caps=[g for g in env._sole if m.geom_type[g]==3]
print("capsule count:",len(caps),"half-length:",[round(float(m.geom_size[g,1]),3) for g in caps],"radius:",[round(float(m.geom_size[g,0]),3) for g in caps])
print("=> full capsule length (2*half+r): %.3f m"%(2*float(m.geom_size[caps[0],1])+float(m.geom_size[caps[0],0])))
# which joints are ankle? names containing Foot
print("ankle-ish joints:",[j['name'] for j in env.r.joints if 'Foot' in j['name'] or 'Ankle' in j['name']])
