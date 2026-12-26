import sys, json, os
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, mujoco
from track_env import RoxyTrackEnv
BC=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc'
env=RoxyTrackEnv(); m=env.m; d=env.d
names=[j['name'] for j in env.r.joints]
env._cache.clear(); env.set_clip(os.path.join(BC,'stand_work_clip.npz')); env.reset(frame=0)
fr=np.abs(m.actuator_forcerange[:,0]); g=np.abs(m.actuator_gainprm[:,0]); thr=fr/g
out=dict(sat_threshold_rad=thr.tolist(), joints=names,
         hip_sat_deg=float(np.degrees(thr[names.index('Left_leg_X')])),
         knee_sat_deg=float(np.degrees(thr[names.index('Left_Knee_X')])),
         ankle_sat_deg=float(np.degrees(thr[names.index('Left_Foot_X')])),
         sigma_rad=0.025, sigma_over_hip_sat=float(0.025/thr[names.index('Left_leg_X')]),
         joints_saturate_below_sigma=int((thr<0.025).sum()), median_sat_deg=float(np.degrees(np.median(thr))),
         gain_hip=float(g[names.index('Left_leg_X')]), gain_knee=float(g[names.index('Left_Knee_X')]),
         forcerange_hip=float(fr[names.index('Left_leg_X')]), forcerange_knee=float(fr[names.index('Left_Knee_X')]),
         forcerange_ankle=float(fr[names.index('Left_Foot_X')]), forcerange_toe=float(fr[names.index('Left_Toe_X')]),
         mass=float(np.sum(m.body_mass)))
json.dump(out,open(os.path.join(BC,'diag_saturation.json'),'w'),indent=1)
print('saved; hip sat %.2f deg, sigma/sat %.1f'%(out['hip_sat_deg'],out['sigma_over_hip_sat']))
