import sys, os, json
sys.path.insert(0, r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import eval_recov_baseline as E
import numpy as np, torch
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
rows=[{'clip_id':'stand_work','npz':os.path.join(E.BC,'stand_work_clip_15s.npz'),'dataset':'SOMA'}]
for name, path in (('ck100k','recov2_run_ck100k.pt'),('ck200k','recov2_run_ck200k.pt'),('ck301k','recov2_run_ck301k.pt')):
    pol=E.load(path)
    sv=[];rec=[];npush=[];pk=[];disp=[];sl=[];af=[];tm=[]
    for ep in range(10):
        roll=E.P.ShapedRoll(env,rows,np.random.default_rng(180+ep)); ob=roll.reset(rows)
        n=0; sl_ep=[]; tt=[]
        while True:
            with torch.no_grad(): a=pol(torch.as_tensor(ob[None],dtype=torch.float32)).numpy()[0]
            ob,rew,term,trunc,info=roll.step(np.clip(a,env.lo,env.hi)); n+=1; sl_ep.append(info.get('slide_v',0.0)); tt.append(info['tilt'])
            if term or trunc: break
        sv.append(n/30); disp.append(float(np.linalg.norm(env.d.qpos[[0,2]]-roll.pos0))); sl.append(float(np.mean(sl_ep))); af.append(roll.n_alt_filt); tm.append(max(tt))
        pl=[p for p in roll.push_log if 'recovered' in p]; npush.append(len(pl)); rec.append(sum(1 for p in pl if p['recovered'])); pk.append(max([p['peak'] for p in pl]) if pl else 0)
    print('%-8s surv %.2f rec %.0f%% (%d/%d) peak %.1f disp %.2f slide %.3f alt_f %.1f tiltmax %.1f'%(name,float(np.mean(sv)),100*sum(rec)/max(1,sum(npush)),sum(rec),sum(npush),float(np.max(pk)),float(np.mean(disp)),float(np.mean(sl)),float(np.mean(af)),float(np.max(tm))))
