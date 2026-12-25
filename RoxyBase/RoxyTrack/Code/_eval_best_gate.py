import sys, json, os, numpy as np, torch
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from eval_ramp import load_policy, eval_set, eval_stand_work
import eval_idle as EID
ROOT=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'; BC=os.path.join(ROOT,'Data','bc')
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
qw=np.load(os.path.join(BC,'q_rest_work.npy')).astype(np.float32)
bc,_=load_policy(os.path.join(BC,'bc_policy.pt'))
cands=json.load(open(os.path.join(BC,'stable_candidates_v2.json'),encoding='utf-8'))['selected_clips']
class Gate:
    def __init__(self,pol,thr,shape): self.pol=pol; self.thr=thr; self.shape=shape
    def __call__(self,x):
        with torch.no_grad():
            o=x.numpy()[0]; v=o[209:212]; sp=float(np.linalg.norm(v[[0,2]])); g=float(np.clip(sp/self.thr,0,1))
            if self.shape=='smooth': g=g*g*(3-2*g)
            a=self.pol(x)
            return g*a+(1.0-g)*torch.as_tensor(qw)[None]
res={}
for nm,thr,shape in (('smooth40',0.40,'smooth'),('smooth30',0.30,'smooth'),('linear50',0.50,'linear')):
    pol=Gate(bc,thr,shape)
    idle=EID.eval_idle(env,pol,n_ep=50); evw=eval_set(env,pol,cands,n_ep=50); s=evw['summary']; st=eval_stand_work(env,pol,n_ep=50)
    res[nm]=dict(idle={k:v for k,v in idle.items() if k!='per_ep'},walk=evw,stand=st,thr=thr,shape=shape)
    print('%-10s | IDLE surv %.2f mpjpe %.3f ok %.2f ncon %.2f | WALKING %.3f guard %.3f gait %.3f surv %.2f±%.2f MPJPE %.3f flight %.3f frozen %d | STAND %.2f frac %.2f'%(
        nm,idle['surv_mean'],idle['mpjpe_mean'],idle['idle_track_ok'],idle['ncon_mean'],s['walking_survival'],s['walking_survival_guard'],s['gait_cycle_frac'],s['surv_mean'],s['surv_std'],s['mpjpe_mean'],s['flight_mean'],s['frozen_episodes'],st['surv_mean'],st['frac_ge_4s']), flush=True)
json.dump(res,open(os.path.join(BC,'gate_best_eval.json'),'w'),indent=1)
print('saved gate_best_eval.json')
