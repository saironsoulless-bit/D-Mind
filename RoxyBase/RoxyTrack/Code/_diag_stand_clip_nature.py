import sys, json
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, torch
from track_env import RoxyTrackEnv
env=RoxyTrackEnv(); m=env.m
STAND=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stand_clip.npz'
env._cache.clear(); env.set_clip(STAND); env.reset(frame=0)
d=env.d
sole=env._sole_heights(d)
print("stand_clip f0: sole heights (m):", np.round(sole,3), "ncon proxy:", env.policy_ncon())
print("  root", np.round(d.qpos[0:3],3), "ncon_ref", env.ref_ncon(0), "ref_margin %.3f"%env.ref_margin(0))
# сравним с walk1 frame 0
env._cache.clear(); env.set_clip(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\npz\LAFAN1\000065.npz'); env.reset(frame=0)
print("walk1 f0: sole heights:", np.round(env._sole_heights(env.d),3), "ncon", env.policy_ncon(), "margin %.3f"%env.ref_margin(0))
# откуда stand_clip: сравним qpos stand_clip[0] с walk1 Q[0]
env._cache.clear(); env.set_clip(STAND); qs=env.Q[0].copy(); env._cache.clear(); env.set_clip(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\dataset_v4\npz\LAFAN1\000065.npz'); qw=env.Q[0].copy()
print("stand_clip Q0 == walk1 Q0 ?", np.allclose(qs,qw,atol=1e-6), "maxdiff", float(np.abs(qs-qw).max()))
# позы: расстояние между стопами
for nm,ds in (('stand_clip',STAND),):
    env._cache.clear(); env.set_clip(ds); env.reset(frame=0)
    lf=env.d.xpos[m.body('Left_Foot').id]; rf=env.d.xpos[m.body('Right_Foot').id]
    print("%s: L foot %s R foot %s  |L-R| horiz %.2f m"%(nm,np.round(lf,3),np.round(rf,3),np.hypot(lf[0]-rf[0],lf[2]-rf[2])))
# hold qpos0 vs hold stand-ref pose ctrl: survival
for nm,ctrl in (('ctrl=qpos0', env.m.qpos0[env.qadr].copy()),):
    env._cache.clear(); env.set_clip(STAND); env.reset(frame=0); s=0
    for k in range(150):
        env.step(np.clip(ctrl,env.lo,env.hi)); s=k+1
        if env.d.qpos[1]<0.6: break
    print("%s on stand clip: %.2f s"%(nm,s/30))
