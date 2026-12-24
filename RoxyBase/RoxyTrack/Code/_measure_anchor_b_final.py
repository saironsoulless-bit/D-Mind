import sys, json
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, torch
from track_env import RoxyTrackEnv
from eval_ramp import load_policy
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
q0=env.m.qpos0[env.qadr].copy(); hr=(env.hi-env.lo)/2.0
STAND=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stand_clip.npz'
bc,_=load_policy(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\bc_policy.pt')
class Z:
    def __call__(self,obs): return torch.zeros((1,48))
def meas(pol, npz, n=10, random_start=False):
    env._cache.clear(); env.set_clip(npz); T=env.T; sq=[]; sq035=[]; pose=[]; steps_tot=0; surv=[]
    for e in range(n):
        env.reset(frame=int(np.random.default_rng(e).integers(0,max(1,T-2))) if random_start else 0)
        nst=0
        for k in range(150):
            with torch.no_grad(): a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
            d=(env.d.qpos[env.qadr]-q0)/hr
            sq.append(float(np.mean(d**2))); sq035.append(float(np.mean(((env.d.qpos[env.qadr]-q0)/0.35)**2)))
            env.step(np.clip(a,env.lo,env.hi)); nst+=1
            if env.d.qpos[1]<0.6: break
        steps_tot+=nst; surv.append(nst/30.0)
    return dict(sq_hr=float(np.mean(sq)), sq_035=float(np.mean(sq035)), steps=steps_tot, surv=float(np.mean(surv)))
a=meas(Z(),STAND); print("ZERO-ACTION stand: surv %.2f steps %d | sq/hr %.4f sq/.35 %.3f -> anchor w=.5/hr %.4f/step w=1 %.4f/step; w=.5/.35 %.4f"%(
    a['surv'],a['steps'],a['sq_hr'],a['sq_035'],0.5*a['sq_hr'],1.0*a['sq_hr'],0.5*a['sq_035']))
b=meas(bc,STAND); print("BC stand: surv %.2f steps %d | sq/hr %.4f sq/.35 %.3f -> w=.5/hr %.4f/step"%(
    b['surv'],b['steps'],b['sq_hr'],b['sq_035'],0.5*b['sq_hr']))
cands=json.load(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stable_candidates_v2.json'))['selected_clips']
c=meas(bc,cands[0]['npz'],10,True); print("BC walk (cand0): surv %.2f steps %d | sq/hr %.4f sq/.35 %.3f -> w=.5/hr %.4f/step"%(
    c['surv'],c['steps'],c['sq_hr'],c['sq_035'],0.5*c['sq_hr']))
# reference A_ref deviation
tot=[]
for cd in cands[:5]:
    env._cache.clear(); env.set_clip(cd['npz']); A=env.A
    dd=(A-q0)/hr; tot.append(float(np.mean(dd**2)))
print("REF walk A_ref: sq/hr mean %.4f -> anchor w=.5 %.4f/step; w=1 %.4f"%(np.mean(tot),0.5*np.mean(tot),np.mean(tot)))
# pose per step from previous: zero 0.303, BC stand 0.422, BC walk 0.415
print("compensation share of zero-stand pose loss (0.415-0.303=0.112/step): w=.5/hr %.0f%% ; w=1/hr %.0f%%"%(
    100*0.5*a['sq_hr']/0.112, 100*1.0*a['sq_hr']/0.112))
