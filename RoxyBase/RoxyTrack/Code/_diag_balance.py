import sys; sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, csv, torch
from track_env import RoxyTrackEnv, bad_clip_ids
from roxy_model import NAMES
from ppo_track2 import Policy, torso_up_y, ET_IDX
ck=torch.load(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\ppo_v13_ck800k.pt',weights_only=False)
pol=Policy(ck['obs_dim'],ck['act_dim'],ck['hidden']); pol.load_state_dict({k:v for k,v in ck['state_dict'].items() if k!='log_std'}); pol.eval()
env=RoxyTrackEnv(); bad=bad_clip_ids()
rows=[r for r in csv.DictReader(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\dataset_manifest.csv',encoding='utf-8')) if r['clip_id'].startswith('LAFAN1/walk1_subject1')]
npz=rows[0]['npz']; env.set_clip(npz); env.reset(frame=0)
reasons={}; slip=[]; ncon=[]; com_sup=[]
for k in range(120):
    with torch.no_grad(): a=pol(torch.as_tensor(env.obs()[None],dtype=torch.float32)).numpy()[0]
    env.step(np.clip(a,env.lo,env.hi))
    t=min(env.frame,env.T-1); pos,quat,tilt,fy=env.model_state(); rpos,rq,rt,rf=env.ref_state(t)
    d=float(np.linalg.norm(pos-rpos,axis=1)[ET_IDX].mean()); mp=float(np.linalg.norm(pos-rpos,axis=1).mean())
    # контакты: геометрии подошв
    con=set()
    for i in range(env.d.ncon):
        c=env.d.contact[i]
        for g in (c.geom1,c.geom2):
            nm=env.m.geom(g).name
            if 'sole' in nm: con.add(nm)
    ncon.append(len(con))
    # скорость скольжения контактных подошв (горизонтальная)
    v=env.d.qvel[:3]
    slip.append(float(np.linalg.norm(v[:2])))
    com=env.d.subtree_com[1]
    # опора: bbox подошв
    com_sup.append(float(com[2]-rpos[:,2].mean()))
    up=torso_up_y(quat)
    r=None
    if up<0.8: r='tilt'
    elif env.d.qpos[1]<0.6: r='h'
    elif d>0.5: r='link'
    elif mp>0.8: r='mpjpe'
    if r: reasons[r]=reasons.get(r,0)+1; print("term at k=%d reason %s tilt=%.2f h=%.2f link=%.2f mpjpe=%.2f ncon=%d slipv=%.2f"%(k,r,np.degrees(np.arccos(np.clip(up,-1,1))),env.d.qpos[1],d,mp,len(con),slip[-1])); break
print("reasons",reasons)
print("mean ncon %.2f  mean slipv %.2f m/s  mean com_z_offset %.3f"%(np.mean(ncon),np.mean(slip),np.mean(com_sup)))
