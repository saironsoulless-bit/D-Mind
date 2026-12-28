import sys, os, json
sys.path.insert(0, r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import diag_slide
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
out={}
for c in ('ppo_vel_shape_3p.pt','ppo_vel_shape_3p_ck301k.pt'):
    out[c]=diag_slide.run(env,c)
json.dump(out, open(os.path.join(diag_slide.BC,'diag_slide_3p.json'),'w'), indent=1)
