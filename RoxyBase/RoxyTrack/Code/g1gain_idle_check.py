import sys, os, json
HERE=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,HERE)
import roxy_model
from track_env import RoxyTrackEnv
from eval_ramp import load_policy
from eval_idle import eval_idle
BC=os.path.join(os.path.dirname(HERE),'Data','bc')
res={}
for tag,xml in (('g1gain',os.path.join(HERE,'roxy_track_v3_g1gain.xml')),('orig',os.path.join(HERE,'roxy_track_v3_pos.xml'))):
    roxy_model.POS_XML=xml
    env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
    pol,ck=load_policy(os.path.join(BC,'distill_policy.pt'))
    idle=eval_idle(env,pol,n_ep=3)
    print('%s: IDLE surv %.2f MPJPE %.3f ncon %.2f idle_track_ok %.2f | full clip f0: %s'%(tag,idle['surv_mean'],idle['mpjpe_mean'],idle['ncon_mean'],idle['idle_track_ok'],idle.get('full_clip_from_f0',{}).get('surv_s',idle.get('full_clip_from_f0',{}))), flush=True)
    res[tag]=idle
json.dump(res,open(os.path.join(BC,'eval_idle_g1gain.json'),'w'),indent=1,default=str)
