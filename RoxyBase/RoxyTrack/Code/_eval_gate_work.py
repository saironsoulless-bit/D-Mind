import sys, json, os, numpy as np, torch
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from eval_ramp import load_policy, eval_set, eval_stand_work
import eval_idle as EID
ROOT=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'; BC=os.path.join(ROOT,'Data','bc')
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
qw=np.load(os.path.join(BC,'q_rest_work.npy')).astype(np.float32)
bc,_=load_policy(os.path.join(BC,'bc_policy.pt'))
dist,_=load_policy(os.path.join(BC,'distill_policy.pt'))
cands=json.load(open(os.path.join(BC,'stable_candidates_v2.json'),encoding='utf-8'))['selected_clips']
class GateWork:
    def __init__(self, pol, thr):
        self.pol=pol; self.thr=thr
    def __call__(self, x):
        with torch.no_grad():
            o=x.numpy()[0]; v=o[212:215]; sp=float(np.linalg.norm(v[[0,2]])); g=float(np.clip(sp/self.thr,0,1))
            a=self.pol(x)
            return g*a + (1.0-g)*torch.as_tensor(qw)[None]
def ev(pol,name):
    idle=EID.eval_idle(env,pol,n_ep=50); evw=eval_set(env,pol,cands,n_ep=50); s=evw['summary']; st=eval_stand_work(env,pol,n_ep=50)
    print('%-30s | IDLE surv %.2f±%.2f mpjpe %.3f ncon %.2f ok %.2f | WALK walking %.3f surv %.2f mpjpe %.3f fl %.3f frozen %d gait %.3f | STAND %.2f frac %.2f'%(
        name,idle['surv_mean'],idle['surv_std'],idle['mpjpe_mean'],idle['ncon_mean'],idle['idle_track_ok'],
        s['walking_survival'],s['surv_mean'],s['mpjpe_mean'],s['flight_mean'],s['frozen_episodes'],s['gait_cycle_frac'],st['surv_mean'],st['frac_ge_4s']), flush=True)
    return dict(idle={k:v for k,v in idle.items() if k!='per_ep'},walk=evw,stand=st)
res=json.load(open(os.path.join(BC,'velocity_gate_eval.json')))
for nm,pol in (('BC',bc),('distill',dist)):
    for thr in (0.05,0.1,0.15,0.3,0.5):
        res['gatework_%s_thr%g'%(nm,thr)]=ev(GateWork(pol,thr),'GATEWORK %s thr=%g'%(nm,thr))
json.dump(res,open(os.path.join(BC,'velocity_gate_eval.json'),'w'),indent=1)
print('saved')
