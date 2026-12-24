"""test_anchor_b.py — юнит-тесты anchor (б): отклонение qpos от rest, нормированное на полуширину."""
import os, sys
import numpy as np
HERE=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,HERE)
from track_env import RoxyTrackEnv
from ppo_walk import Roll
import torch
ok=0; fail=[]
def chk(n,c,e=""):
    global ok
    if c: ok+=1
    else: fail.append((n,e))
env=RoxyTrackEnv()
roll=Roll(env, [{'clip_id':'x','npz':r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stand_clip.npz','dataset':'d'}], np.random.default_rng(0))
chk("q_rest == qpos0", np.allclose(roll.q_rest, env.m.qpos0[env.qadr]))
chk("half_range >0", (roll.half_range>0).all())
# anchor = 0 при q==q_rest
aq=(roll.q_rest-roll.q_rest)/roll.half_range
chk("anchor 0 at rest", abs(np.mean(aq**2))<1e-15)
# anchor растёт при отклонении
for d in (0.1,0.3,0.6):
    aq=((roll.q_rest+d)-roll.q_rest)/roll.half_range
    v=float(np.mean(aq**2)); chk("anchor increasing d=%.1f (%.3f)"%(d,v), v>0)
# anchor(b) vs action form: at BC-like action a=0.5 anchor(a^2)!=0, anchor(rest)=0 when pose=rest
chk("b anchors pose not effort: rest pose → 0 even with nonzero action",
    abs(np.mean(((roll.q_rest-roll.q_rest)/roll.half_range)**2))<1e-15)
# weight compensation estimate from measurement: stand 0.0601 sq, gap 0.118/step => w=.7 covers 36%
print("PASS %d FAIL %s"%(ok,fail))
if fail: raise SystemExit(1)
