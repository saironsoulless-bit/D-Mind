import sys, os
HERE=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,HERE)
import reward_arith_onesided as A
import numpy as np, torch
from track_env import RoxyTrackEnv
A.V_TARGET=0.2
P=A.P; P.V_TARGET=0.2
env=RoxyTrackEnv(); r=env.ensure_reflex(True,True); r.spring*=0.3; r.damper*=0.3; r.vest_k*=0.3
for ckf in ('ppo_vel_shape_3a.pt','ppo_vel_shape_3c_ck501k.pt','ppo_vel_shape_2e_ck200k.pt','ppo_vel_shape_3c.pt'):
    pol=A.load(ckf); o=A.run(env,pol,'onesided')
    print('%-30s vfwd %+.3f surv %5.2f rew %.4f | r_vel-term %.3f'%(ckf,o['vfwd'],o['surv'],o['rew'],o['terms']['r_vel']))
