import sys, json, os
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, mujoco
from track_env import RoxyTrackEnv
ROOT=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'; BC=os.path.join(ROOT,'Data','bc')
env=RoxyTrackEnv(); m=env.m; d=env.d; names=[j['name'] for j in env.r.joints]
fr=np.abs(m.actuator_forcerange[:,0])
cands=json.load(open(os.path.join(BC,'stable_candidates_v2.json'),encoding='utf-8'))['selected_clips']
env._cache.clear(); env.set_clip(cands[0]['npz']); Q=env.Q; T=env.T; dt=1/30
qj=Q[:,7:]; qdj=np.gradient(qj,dt,axis=0); qddj=np.gradient(qdj,dt,axis=0)
m.opt.disableflags |= int(mujoco.mjtDisableBit.mjDSBL_ACTUATION)
taus=[]
for t in range(3,T-3):
    d.qpos[:]=Q[t]; d.qvel[:]=0.0; d.qvel[6:]=qdj[t]; d.qacc[:]=0.0
    mujoco.mj_forward(m,d)
    d.qacc[6:]=qddj[t]
    mujoco.mj_inverse(m,d)
    taus.append(d.qfrc_inverse[6:].copy())
taus=np.array(taus); mx=np.abs(taus).max(axis=0); rms=np.sqrt((taus**2).mean(axis=0))
for n in ('Left_leg_X','Left_Knee_X','Left_Foot_X'):
    i=names.index(n); print('%-12s max|tau| %.1f rms %.1f limit %.0f'%(n,mx[i],rms[i],fr[i]))
ratio=mx/fr
print('max ratio over joints %.2f at %s ; n joints ratio>1: %d/48'%(ratio.max(),names[ratio.argmax()],int((ratio>1).sum())))
print('top5:', [(names[i],round(float(ratio[i]),2)) for i in np.argsort(-ratio)[:6]])
print('global max|qacc| joints %.1f'%np.abs(qddj).max())
m.opt.disableflags &= ~int(mujoco.mjtDisableBit.mjDSBL_ACTUATION)
