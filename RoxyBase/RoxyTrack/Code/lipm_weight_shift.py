"""lipm_weight_shift.py — может ли модель сдвинуть CoM на ~0.1 м вбок к опорной стопе (weight shift),
прежде чем поднять другую ногу? Это недостающий элемент для одношагового oracle.

Тест: стойка stand_work, статически задаём абдукцию (leg_Z) и/или наклон, смотрим CoM x,
и сколько держится.
"""
import sys, os, json
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import numpy as np
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
from track_env import RoxyTrackEnv
from ppo_vel import foot_contacts
from ppo_track2 import torso_up_y

BC = os.path.join(os.path.dirname(HERE), 'Data', 'bc')
CLIP = os.path.join(BC, 'stand_work_clip_15s.npz')


def try_shift(env, dq_z=0.0, dq_x=0.0, sign=1, t_hold=1.5, ramp=0.3):
    env._cache.clear(); env.set_clip(CLIP); env.reset(frame=0)
    idx = {j['name']: i for i, j in enumerate(env.r.joints)}
    qw = np.load(os.path.join(BC, 'q_rest_work.npy')).astype(float)
    n = 0; comx = []; tilt = []
    for k in range(int((ramp + t_hold) * 30)):
        a = min(1.0, k / max(1.0, ramp * 30))
        ctrl = qw.copy()
        ctrl[idx['Left_leg_Z']] += sign * dq_z * a
        ctrl[idx['Right_leg_Z']] += sign * dq_z * a
        ctrl[idx['Left_leg_X']] += dq_x * a
        ctrl[idx['Right_leg_X']] += dq_x * a
        env.step(np.clip(ctrl, env.lo, env.hi)); n += 1
        comx.append(float(env.d.subtree_com[1][0])); tilt.append(float(env.model_state()[2]))
        if float(env.d.qpos[1]) < .6 or torso_up_y(env.model_state()[1]) < .80: break
    return dict(n=n, surv=round(n / 30.0, 2), comx_end=round(comx[-1], 3), comx_max=round(max(comx), 3),
                comx_min=round(min(comx), 3), tilt_max=round(max(tilt), 1))


if __name__ == '__main__':
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= .3; r.damper *= .3; r.vest_k *= .3
    env._cache.clear(); env.set_clip(CLIP); env.reset(frame=0)
    print('start CoM x %.4f, feet x: L %.3f R %.3f' % (
        float(env.d.subtree_com[1][0]),
        env.d.geom_xpos[[g for g in env._sole if 'Left' in env.m.geom(g).name][0]][0],
        env.d.geom_xpos[[g for g in env._sole if 'Right' in env.m.geom(g).name][0]][0]))
    out = []
    for dqz in (0.1, 0.2, 0.3, 0.45, 0.6, 0.75):
        for sign in (1, -1):
            o = try_shift(env, dq_z=dqz, sign=sign); out.append(dict(dqz=dqz, sign=sign, **o))
            print(out[-1], flush=True)
    json.dump(out, open(os.path.join(BC, 'lipm_weight_shift.json'), 'w'), indent=1)
