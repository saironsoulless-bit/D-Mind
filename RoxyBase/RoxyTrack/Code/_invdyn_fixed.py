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
    d.qpos[:]=Q[t]; d.qvel[:6]=0.0; d.qvel[6:]=qdj[t]; d.qacc[:6]=0.0; d.qacc[6:]=qddj[t]
    mujoco.mj_forward(m,d); mujoco.mj_inverse(m,d)
    taus.append(d.qfrc_inverse[6:].copy())
taus=np.array(taus); mx=np.abs(taus).max(axis=0); rms=np.sqrt((taus**2).mean(axis=0))
print('clip0: hip max %.1f rms %.1f (lim %.0f) | knee max %.1f rms %.1f (lim %.0f) | ankle max %.1f rms %.1f (lim %.0f)'%(
 mx[names.index('Left_leg_X')],rms[names.index('Left_leg_X')],fr[names.index('Left_leg_X')],
 mx[names.index('Left_Knee_X')],rms[names.index('Left_Knee_X')],fr[names.index('Left_Knee_X')],
 mx[names.index('Left_Foot_X')],rms[names.index('Left_Foot_X')],fr[names.index('Left_Foot_X')]))
ratio=mx/fr
print('max ratio over joints %.2f at %s ; n joints ratio>1: %d/48'%(ratio.max(),names[ratio.argmax()],int((ratio>1).sum())))
print('top5 ratios:', sorted(zip(np.round(ratio,2),names),reverse=True)[:5])
m.opt.disableflags &= ~int(mujoco.mjtDisableBit.mjDSBL_ACTUATION)
