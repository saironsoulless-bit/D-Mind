import sys, os, json
HERE=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,HERE)
import numpy as np, torch
import ppo_vel_shape as P
P.W_VEL=1.0; P.W_UP=0.3; P.W_GAIT=1.0; P.W_LIFT=1.5; P.W_DS=0.4; P.W_SHUF=0.25; P.W_COM=0.5; P.W_ALIVE=0.5
P.GAIT_MODE='phase'; P.PHASE_T=1.0; P.V_TARGET=0.3; P.LIFT_TARGET=0.05; P.LIFT_SIGMA=0.025; P.EP_CAP=450
P.COM_MODE='onesided'; P.VEL_PROG=True; P.W_PROG=0.4; P.W_LOCK=0.6; P.W_YAW_RATE=0.15; P.W_STALL=0.25
P.W_SLIDE=0.8; P.SLIDE_VTH=0.2; P.SOFT_TERM=True; P.PUSH_ON=True; P.W_REC=0.5
P.TILT_PEN=1000.0; P.TILT_PEN_W=0.0; P.SOFT_TILT=45.0; P.SOFT_MARG=-0.20; P.PUSH_LO=2.0; P.PUSH_HI=5.0
from track_env import RoxyTrackEnv
from bc_train_fast import Policy
BC=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc'
def load(p):
    ck=torch.load(os.path.join(BC,p),weights_only=False); pol=Policy(ck['obs_dim'],ck['act_dim'],ck.get('hidden',256)); pol.load_state_dict({k:v for k,v in ck['state_dict'].items() if k!='log_std'},strict=False); pol.eval(); return pol
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
rows=[{'clip_id':'stand_work','npz':os.path.join(BC,'stand_work_clip_15s.npz'),'dataset':'SOMA'}]
out={}
for name,path in (('recov2_400k','recov2_run.pt'),('recov2_ck100k','recov2_run_ck100k.pt'),('stage2e','ppo_vel_shape_2e_ck200k.pt')):
    pol=load(path); agg=dict(post=[],peak=[],dec=[],sumrec=[],win=[])
    for ep in range(10):
        roll=P.ShapedRoll(env,rows,np.random.default_rng(500+ep)); ob=roll.reset(rows)
        tilts=[]; rr=[]; push_at=None; n=0
        while True:
            with torch.no_grad(): a=pol(torch.as_tensor(ob[None],dtype=torch.float32)).numpy()[0]
            ob,rew,term,trunc,info=roll.step(np.clip(a,env.lo,env.hi)); n+=1
            tilts.append(float(info['tilt'])); rr.append(float(info['r_recover']))
            if push_at is None and roll.cur_push is not None: push_at=n
            if term or trunc: break
        if push_at:
            post=tilts[push_at:]; pk=max(post); pi=int(np.argmax(post)); dec=post[pi:]
            agg['post'].append(len(post)); agg['peak'].append(pk)
            agg['dec'].append(sum(1 for i in range(1,len(dec)) if dec[i]<dec[i-1]-0.2))
            agg['sumrec'].append(sum(rr[push_at:]))
            agg['win'].append(sum(1 for t in post if 25<=t<45))
    print('%-14s post_push_frames med %.1f (%.2f s) | peak %.1f | dec_frames med %.1f | sum_r_rec %.0f%% mean %.3f | frames 25-45 med %.1f'%(
        name, float(np.median(agg['post'])), float(np.median(agg['post']))/30, float(np.mean(agg['peak'])), float(np.median(agg['dec'])), 100*np.mean([d>0 for d in agg['dec']]), float(np.mean(agg['sumrec'])), float(np.median(agg['win']))))
    print('   per-episode dec-plus:', [int(d>0) for d in agg['dec']], 'win:', [int(w) for w in agg['win']])
    out[name]=dict(post=float(np.median(agg['post'])),peak=float(np.mean(agg['peak'])),dec_plus=float(np.mean([d>0 for d in agg['dec']])),sumrec=float(np.mean(agg['sumrec'])),win=float(np.median(agg['win'])))
json.dump(out, open(os.path.join(BC,'diag_recov2.json'),'w'), indent=1)
