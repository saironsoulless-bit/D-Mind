import sys, json, os
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
from roxy_model import NAMES
from export_player_data import BODY_BONES, FINGER_BONES
ROOT=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'
d=json.load(open(os.path.join(ROOT,'Player','player_data.json'),encoding='utf-8'))
names=BODY_BONES+FINGER_BONES
bones=d['bones']
env=RoxyTrackEnv(); env._cache.clear(); env.set_clip(os.path.join(ROOT,'Data','bc','stand_work_clip.npz')); env.reset(frame=0)
# build a 1-frame episode: policy ref = stand_work pose
ppos,pquat,_,_=env.model_state()
frames=[]
skel=json.load(open(os.path.join(ROOT,'Data','roxy_skeleton.json'),encoding='utf-8'))
q=np.zeros((len(names),4),np.float32); q[:,0]=1
for i,n in enumerate(names):
    if n in NAMES: q[i]=pquat[NAMES.index(n)]
    elif n in skel: q[i]=skel[n]['worldQuat']
frames.append({'t':0.0,'policy':{'q':np.round(q,4).tolist(),'root':np.round(env.d.qpos[0:3],4).tolist(),'p':np.round(np.asarray(ppos),4).tolist()},
               'ref':{'q':np.round(q,4).tolist(),'root':np.round(env.d.qpos[0:3],4).tolist(),'p':np.round(np.asarray(ppos),4).tolist()},
               'm':{'mpjpe':0.0,'ncon':env.policy_ncon(),'ncon_ref':env.ref_ncon(0),'h':round(float(env.d.qpos[1]),3)}})
data={'bones':bones,'order':names,'episodes':[{'ckpt':'q_rest_work (idle A073 f0)','clip':'STAND_WORK','frames':frames,'summary':{'survival_s':0,'mpjpe':0,'flight':0}}],'meta':{'built':'make_rest_work_preview.py','note':'rest_work stance preview'}}
out=os.path.join(ROOT,'Player','rest_work.json')
json.dump(data,open(out,'w'),separators=(',',':')); print('saved',out)
