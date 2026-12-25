import sys, numpy as np, torch, csv, json
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from eval_ramp import load_policy
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
man=list(csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\dataset_manifest.csv',encoding='utf-8')))
idle=[x for x in man if x['clip_id']=='SomaUniform/221125/neutral_idle_loop_001/A073'][0]
cands=json.load(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stable_candidates_v2.json'))['selected_clips']
# reference root linear speed per frame
def speeds(npz):
    env._cache.clear(); env.set_clip(npz); T=env.T
    sp=[]
    for t in range(T):
        _,rv,_=env._ref_root(t); sp.append(float(np.linalg.norm(rv[:2])))
    return np.array(sp)
si=speeds(idle['npz']); print('idle ref speed: mean %.3f p90 %.3f max %.3f'%(si.mean(),np.percentile(si,90),si.max()))
sw=[]
for c in cands[:6]:
    s=speeds(c['npz']); sw.append(s); print('  walk %-40s mean %.3f p10 %.3f p50 %.3f'%(c['clip_id'][-40:],s.mean(),np.percentile(s,10),np.percentile(s,50)))
sw=np.concatenate(sw); print('walk ref speed overall: mean %.3f p10 %.3f p50 %.3f'%(sw.mean(),np.percentile(sw,10),np.percentile(sw,50)))
for thr in (0.05,0.1,0.15,0.2):
    gi=np.clip(si/thr,0,1); gw=np.clip(sw/thr,0,1)
    print('thr %.2f: idle gate mean %.3f (frac<.1: %.2f) | walk gate mean %.3f (frac>.9: %.2f)'%(thr,gi.mean(),(gi<0.1).mean(),gw.mean(),(gw>0.9).mean()))
