import sys, json, time
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from eval_ramp import load_policy, eval_set, eval_stand
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
cands=json.load(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stable_candidates_v2.json'))['selected_clips']
p,_=load_policy(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\ppo_ramp4.pt')
t0=time.time(); ev=eval_set(env,p,[cands[0]],n_ep=50); print('one clip 50 ep: %.1f s'%(time.time()-t0))
print(json.dumps(ev['summary'],ensure_ascii=False)); print(ev['per_clip'][0])
t0=time.time(); st=eval_stand(env,p,25); print('stand: %.1f s'%(time.time()-t0), st)
