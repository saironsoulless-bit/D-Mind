import sys, json, os
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, mujoco
from track_env import RoxyTrackEnv
ROOT=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'; BC=os.path.join(ROOT,'Data','bc')
env=RoxyTrackEnv(); m=env.m; d=env.d; names=[j['name'] for j in env.r.joints]
fr=np.abs(m.actuator_forcerange[:,0])
cands=json.load(open(os.path.join(BC,'stable_candidates_v2.json'),encoding='utf-8'))['selected_clips']
def smooth(x,k=7):
    w=np.hanning(k); w/=w.sum()
    return np.apply_along_axis(lambda c: np.convolve(c,w,'same'), 0, x)
m.opt.disableflags |= int(mujoco.mjtDisableBit.mjDSBL_ACTUATION)
out=[]
for c in cands[:6]:
    env._cache.clear(); env.set_clip(c['npz']); Q=env.Q; T=env.T; dt=1/30
    qj=smooth(Q[:,7:],9); qdj=np.gradient(qj,dt,axis=0); qddj=np.gradient(qdj,dt,axis=0)
    taus=[]
    for t in range(6,T-6):
        d.qpos[:]=Q[t]; d.qvel[:]=0.0; d.qvel[6:]=qdj[t]; d.qacc[:]=0.0
        mujoco.mj_forward(m,d); d.qacc[6:]=qddj[t]; mujoco.mj_inverse(m,d)
        taus.append(d.qfrc_inverse[6:].copy())
    taus=np.array(taus); mx=np.abs(taus).max(axis=0); rms=np.sqrt((taus**2).mean(axis=0))
    out.append(dict(clip=c['clip_id'][-40:],hip_max=float(mx[names.index('Left_leg_X')]),hip_rms=float(rms[names.index('Left_leg_X')]),
        knee_max=float(mx[names.index('Left_Knee_X')]),knee_rms=float(rms[names.index('Left_Knee_X')]),
        ankle_max=float(mx[names.index('Left_Foot_X')]),ankle_rms=float(rms[names.index('Left_Foot_X')]),
        toe_max=float(mx[names.index('Left_Toe_X')]),ratio=float((mx/fr).max()),argmax=names[int(np.argmax(mx/fr))]))
    o=out[-1]; print('%-42s hip max %5.0f rms %4.0f | knee max %5.0f rms %3.0f | ankle max %4.0f | toe max %4.0f | ratio %.2f %s'%(
      o['clip'][-42:],o['hip_max'],o['hip_rms'],o['knee_max'],o['knee_rms'],o['ankle_max'],o['toe_max'],o['ratio'],o['argmax']))
json.dump(out,open(os.path.join(BC,'diag_invdyn_smooth.json'),'w'),indent=1)
