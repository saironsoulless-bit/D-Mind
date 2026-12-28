"""reward_v2_arith2.py — арифметика reward v2 с ТОЧНЫМИ приказными весами
(r_vel 1.0, up .3, alive .5, gait .4, lift 1.7, lift_target .045 sigma .025 как в stage2e,
 com .5 one-sided, prog .4, lock .6, yaw-rate .15, shuf .25, ds .4, slide .8, timing 1.0, tilt linear .4).

Сравниваем 4 сценария; если СТОП -> пересчёт весов (reward_v2_arith3_weightsearch).
"""
import sys, os, json
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import numpy as np, torch
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
from track_env import RoxyTrackEnv
import ppo_vel_shape_v2 as P
import reward_v2_arith as A

BC = os.path.join(os.path.dirname(HERE), 'Data', 'bc')

SCEN = [
    ('стояние', 'zero_work_baked.pt', 'stand'),
    ('стояние', 'distill_policy.pt', 'stand'),
    ('марш', 'recov2_run_ck100k.pt', 'stand'),
    ('марш', 'ppo_vel_shape_3a.pt', 'stand'),
    ('качание', 'distill_policy.pt', 'idle'),
    ('качание', 'balance_work_baked.pt', 'stand'),
    ('шаг', 'ppo_vel_shape_2e_ck200k.pt', 'stand'),
    ('шаг', 'ppo_vel_shape_3p.pt', 'stand'),
    ('шаг', 'ppo_vel_shape_3d_ck301k.pt', 'stand'),
    ('шаг', 'ppo_vel_shape_3e.pt', 'stand'),
]


def set_weights(w):
    P.W_ALIVE = w['alive']; P.W_VEL = w['r_vel']; P.W_UP = w['r_up']; P.W_GAIT = w['r_gait']
    P.W_LIFT = w['r_lift']; P.W_DS = w['r_ds']; P.W_SHUF = w['r_shuf']; P.W_COM = w['r_com']
    P.W_PROG = w['r_root_prog']; P.W_LOCK = w['r_lock']; P.W_YAW_RATE = w['r_yaw_rate']
    P.W_STALL = w.get('r_stall', 0.0); P.W_SLIDE = w['r_slide']; P.W_TIMING = w['r_timing']
    P.TILT_LIN_W = w['r_tilt'] if 'r_tilt' in w else 1.0
    P.LIFT_TARGET = w.get('lift_target', 0.05); P.LIFT_SIGMA = w.get('lift_sigma', 0.025)


def ordered_weights():
    return {'alive': 0.5, 'r_vel': 1.0, 'r_up': 0.3, 'r_gait': 0.4, 'r_lift': 1.7, 'r_ds': 0.4, 'r_shuf': 0.25,
            'r_com': 0.5, 'r_root_prog': 0.4, 'r_lock': 0.6, 'r_yaw_rate': 0.15, 'r_stall': 0.0, 'r_slide': 0.8,
            'r_timing': 1.0, 'r_tilt': 1.0, 'lift_target': 0.045, 'lift_sigma': 0.025}


def run_all(tag, w):
    set_weights(w)
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    out = []
    for name, ck, clip in SCEN:
        o = A.run(env, ck, clip); o['scenario'] = name
        # пересчёт: у A.run weighted по P.W_* (текущим) — ок
        out.append(o)
        print('%-9s %-28s %-5s n %3d rew %+.3f v %+.3f single %.2f' % (name, ck, clip, o['n'], o['rew_mean'], o['vprog_mean'], o['single_frac']), flush=True)
    json.dump({'tag': tag, 'weights': w, 'results': out},
              open(os.path.join(BC, 'reward_v2_arith_%s.json' % tag), 'w'), indent=1)
    return out


if __name__ == '__main__':
    w = ordered_weights()
    out = run_all('ordered', w)
    by = {}
    for o in out: by.setdefault(o['scenario'], []).append(o['rew_mean'])
    print('\nORDERED VERDICT:')
    for k, v in by.items(): print('  %-9s %s' % (k, ['%+.3f' % x for x in v]))
    print('max stand %.3f march %.3f sway %.3f | min step %.3f' % (
        max(by['стояние']), max(by['марш']), max(by['качание']), min(by['шаг'])))
