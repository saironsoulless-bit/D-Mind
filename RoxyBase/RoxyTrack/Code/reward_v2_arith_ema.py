"""reward_v2_arith_ema.py — арифметика reward v2 с EMA-маской (v_ema = .9*v_ema + .1*vprog).

Мгновенная маска |vprog|<.1 протекает: марш на месте 3f колеблется ±.26 → 83% кадров «moving» →
получает gait/lift. EMA (τ≈0.33 c) даёт |v_ema|<.1 для марша и >.1 для шага.
Прогон: ordered-веса и reweight-веса, 450 шагов, без толчков, 4 сценария (+3f как марш).
"""
import sys, os, json
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import numpy as np
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
from track_env import RoxyTrackEnv
import ppo_vel_shape_v2 as P
import reward_v2_arith as A

BC = os.path.join(os.path.dirname(HERE), 'Data', 'bc')

SCEN = [
    ('стояние', 'zero_work_baked.pt', 'stand'),
    ('стояние', 'distill_policy.pt', 'stand'),
    ('стояние', 'balance_work_baked.pt', 'stand'),
    ('марш', 'recov2_run_ck100k.pt', 'stand'),
    ('марш', 'ppo_vel_shape_3a.pt', 'stand'),
    ('марш', 'ppo_vel_shape_3f_ck200k.pt', 'stand'),
    ('качание', 'distill_policy.pt', 'idle'),
    ('качание', 'ppo_vel_shape_3e.pt', 'stand'),
    ('качание', 'ppo_vel_shape_3e_ck301k.pt', 'stand'),
    ('качание', 'ppo_vel_shape_2b_ck200k.pt', 'stand'),
    ('шаг', 'ppo_vel_shape_2e_ck200k.pt', 'stand'),
    ('шаг', 'ppo_vel_shape_3p.pt', 'stand'),
    ('шаг', 'ppo_vel_shape_3d_ck301k.pt', 'stand'),
    ('шаг', 'ppo_vel_shape_3j_ck200k.pt', 'stand'),
]

ORDERED = {'alive': 0.5, 'r_vel': 1.0, 'r_up': 0.3, 'r_gait': 0.4, 'r_lift': 1.7, 'r_ds': 0.4, 'r_shuf': 0.25,
           'r_com': 0.5, 'r_root_prog': 0.4, 'r_lock': 0.6, 'r_yaw_rate': 0.15, 'r_stall': 0.0, 'r_slide': 0.8,
           'r_timing': 1.0, 'r_tilt': 1.0, 'lift_target': 0.045, 'lift_sigma': 0.025}

REWEIGHT = {'alive': 0.5, 'r_vel': 2.0, 'r_up': 0.1, 'r_gait': 3.0, 'r_lift': 4.0, 'r_ds': 0.4, 'r_shuf': 0.25,
            'r_com': 0.5, 'r_root_prog': 1.5, 'r_lock': 0.6, 'r_yaw_rate': 0.15, 'r_stall': 0.0, 'r_slide': 0.8,
            'r_timing': 1.0, 'r_tilt': 1.0, 'lift_target': 0.045, 'lift_sigma': 0.025}


def set_weights(w):
    P.W_ALIVE = w['alive']; P.W_VEL = w['r_vel']; P.W_UP = w['r_up']; P.W_GAIT = w['r_gait']
    P.W_LIFT = w['r_lift']; P.W_DS = w['r_ds']; P.W_SHUF = w['r_shuf']; P.W_COM = w['r_com']
    P.W_PROG = w['r_root_prog']; P.W_LOCK = w['r_lock']; P.W_YAW_RATE = w['r_yaw_rate']
    P.W_STALL = 0.0; P.W_SLIDE = w['r_slide']; P.W_TIMING = w['r_timing']
    P.LIFT_TARGET = w['lift_target']; P.LIFT_SIGMA = w['lift_sigma']; P.TILT_LIN_W = 0.4


def run_all(tag, w, env):
    set_weights(w)
    out = []
    for name, ck, clip in SCEN:
        try:
            o = A.run(env, ck, clip); o['scenario'] = name; out.append(o)
            print('%-8s %-30s %-5s n %3d rew %+.3f v %+.3f tilt %4.1f single %.2f mov %.2f' % (
                name, ck, clip, o['n'], o['rew_mean'], o['vprog_mean'], o['tilt_mean'], o['single_frac'],
                o['moving_frac']), flush=True)
        except Exception as e:
            print('ERR', name, ck, str(e)[:120])
    json.dump({'tag': tag, 'weights': w, 'results': out},
              open(os.path.join(BC, 'reward_v2_arith_ema_%s.json' % tag), 'w'), indent=1)
    return out


def verdict(out, tag):
    by = {}
    for o in out: by.setdefault(o['scenario'], []).append(o['rew_mean'])
    st = max(by['стояние']); mr = max(by['марш']); sw = max(by['качание']); sp = min(by['шаг'])
    ok = sp > max(st, mr, sw)
    print('  [%s] max stand %.3f | max march %.3f | max sway %.3f | min step %.3f -> %s' % (
        tag, st, mr, sw, sp, 'PASS' if ok else 'STOP'), flush=True)
    return dict(max_stand=st, max_march=mr, max_sway=sw, min_step=sp, verdict='PASS' if ok else 'STOP')


if __name__ == '__main__':
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    print('=== EMA mask, ORDERED weights ===', flush=True)
    vA = verdict(run_all('ordered', ORDERED, env), 'ordered')
    print('=== EMA mask, REWEIGHT weights ===', flush=True)
    vB = verdict(run_all('reweight', REWEIGHT, env), 'reweight')
    json.dump({'ordered': vA, 'reweight': vB}, open(os.path.join(BC, 'reward_v2_arith_ema_verdict.json'), 'w'), indent=1)
