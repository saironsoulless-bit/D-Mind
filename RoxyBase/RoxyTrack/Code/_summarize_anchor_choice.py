import sys, json
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
# сводка масштабов anchor(b): penalty per step / per episode at w, sigma
stand_sq035, walk_sq035 = 1.481, 1.313     # mean((q-q0)/0.35)^2 per step (BC, 10 ep.)
steps_s, steps_w = 31, 23
pose_s, pose_w = 13.07, 9.55
print("anchor(b) = w * mean(((q-q0)/sigma)^2), rest = qpos0 (bind-rest):")
for sig in (0.35, 0.7, 1.0):
    f=(0.35/sig)**2
    print(" sigma %.2f: stand sq/step %.3f walk %.3f | w=0.5: stand %.1f/ep walk %.1f/ep | w=1.0: stand %.1f walk %.1f"%(
        sig, stand_sq035*f, walk_sq035*f, 0.5*stand_sq035*f*steps_s, 0.5*walk_sq035*f*steps_w,
        1.0*stand_sq035*f*steps_s, 1.0*walk_sq035*f*steps_w))
print("pose per episode: stand %.2f walk %.2f (BC)"%(pose_s,pose_w))
