import sys, numpy as np, csv
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from eval_ramp import load_policy
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
man=list(csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\dataset_manifest.csv',encoding='utf-8')))
row=[x for x in man if x['clip_id']=='SomaUniform/221125/neutral_idle_loop_001/A073'][0]
env._cache.clear(); env.set_clip(row['npz']); T=env.T
qw=np.load(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\q_rest_work.npy')
def run(start, mode='qwork'):
    env.reset(frame=start); mp=[]; 
    for k in range(min(300,T-start-1)):
        if mode=='qwork': a=qw
        elif mode=='ref': a=env.A[min(env.frame+1,T-1)]
        env.step(np.clip(a,env.lo,env.hi)); t=min(env.frame,T-1); p,qq,_,_=env.model_state(); rp,_,_,_=env.ref_state(t)
        mp.append(float(np.linalg.norm(p-rp,axis=1).mean()))
        if env.d.qpos[1]<0.6: break
    return len(mp), float(np.mean(mp)) if mp else 0
res=[run(f0) for f0 in range(0,T-1,10)]
st=np.array([x[0] for x in res]); E=np.mean([x[1] for x in res])
print("qwork teacher over start frames (step 10): n=%d surv mean %.2fs median %.2f min %.2f max %.2f | frac full(300) %.2f | mean MPJPE %.4f"%(
  len(res),st.mean()/30,np.median(st)/30,st.min()/30,st.max()/30,(st>=300).mean(),E))
resr=[run(f0,'ref') for f0 in range(0,T-1,20)]
str_=np.array([x[0] for x in resr]); 
print("ref-PD teacher over starts: surv mean %.2fs mean MPJPE %.4f"%(str_.mean()/30,np.mean([x[1] for x in resr])))
