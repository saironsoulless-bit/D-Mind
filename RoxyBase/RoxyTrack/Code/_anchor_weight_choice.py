import sys, json
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, torch
from track_env import RoxyTrackEnv
from eval_ramp import load_policy
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
# per-step pose numbers from earlier logs:
zero_pose_step=45.17/149; bc_stand_pose_step=13.07/31; bc_walk_pose_step=9.55/23
gap=bc_stand_pose_step-zero_pose_step
print("per-step pose: zero-stand %.3f, BC-stand %.3f => gap %.3f/step ; BC-walk %.3f"%(zero_pose_step,bc_stand_pose_step,gap,bc_walk_pose_step))
print("anchor(b)=w*mean(((q-q0)/halfrange)^2): stand sq 0.0601, walk sq 0.0799, A_ref sq 0.0482")
for w in (0.5,0.7,1.0):
    print("  w=%.1f: stand penalty %.3f/step = %.0f%% gap | walk penalty %.3f/step (%.1f%% of walk pose, %.1f%% of rew~1.0)"%(
        w,w*0.0601,100*w*0.0601/gap,w*0.0799,100*w*0.0799/bc_walk_pose_step,w*0.0799/1.0*100))
print("CHOICE: w=0.7 (37% of stand pose gap, walk 14% of pose) — noticeable compensation without touching walk much")
