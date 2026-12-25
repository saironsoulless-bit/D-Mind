import sys, json, os, numpy as np, torch
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from eval_ramp import load_policy
import eval_idle as EID
from eval_idle import IDLE_NPZ
ROOT=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'; BC=os.path.join(ROOT,'Data','bc')
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
qw=np.load(os.path.join(BC,'q_rest_work.npy')).astype(np.float32)
bc,_=load_policy(os.path.join(BC,'bc_policy.pt'))
dist,_=load_policy(os.path.join(BC,'distill_policy.pt'))

def rv_speed(obs):
    v=obs[209:212]; return float(np.linalg.norm(v[[0,2]]))

class Gate:
    def __init__(self, pol, thr, base='zero', mode='mul'):
        self.pol=pol; self.thr=thr; self.base=base; self.mode=mode
    def __call__(self, x):
        # x: tensor (1,219)
        with torch.no_grad():
            o=x.numpy()[0]; sp=rv_speed(o); g=float(np.clip(sp/self.thr,0,1))
            if self.pol is None:
                a=torch.zeros((1,48),dtype=torch.float32)
            else:
                a=self.pol(x)
            if self.base=='zero':
                out=g*a
            else:
                qw_t=torch.as_tensor(qw)[None]
                out=g*a+(1-g)*qw_t
        return out

def eval_all(pol, name, thr=None):
    idle=EID.eval_idle(env,pol,n_ep=50); 
    # walk
    cands=json.load(open(os.path.join(BC,'stable_candidates_v2.json'),encoding='utf-8'))['selected_clips']
    from eval_ramp import eval_set
    ev=eval_set(env,pol,cands,n_ep=50); s=ev['summary']
    from eval_ramp import eval_stand_work
    st=eval_stand_work(env,pol,n_ep=50)
    print('%-28s | IDLE surv %.2f±%.2f mpjpe %.3f ncon %.2f ok %.2f | WALK walking %.3f surv %.2f mpjpe %.3f fl %.3f frozen %d gait %.3f | STAND %.2f frac %.2f'%(
        name, idle['surv_mean'], idle['surv_std'], idle['mpjpe_mean'], idle['ncon_mean'], idle['idle_track_ok'],
        s['walking_survival'], s['surv_mean'], s['mpjpe_mean'], s['flight_mean'], s['frozen_episodes'], s['gait_cycle_frac'],
        st['surv_mean'], st['frac_ge_4s']), flush=True)
    return dict(idle={k:v for k,v in idle.items() if k!='per_ep'}, walk=ev, stand=st)

res={}
for thr in (0.03, 0.05, 0.15):
    res['gate_bc_zero_thr%g'%thr]=eval_all(Gate(bc,thr,'zero'), 'GATE BC*zero thr=%g'%thr)
for thr in (0.03, 0.05):
    res['gate_dist_zero_thr%g'%thr]=eval_all(Gate(dist,thr,'zero'), 'GATE distill*zero thr=%g'%thr)
json.dump(res, open(os.path.join(BC,'velocity_gate_eval.json'),'w'), indent=1)
print('saved velocity_gate_eval.json')
