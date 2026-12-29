"""arith_t3c.py — задача-0 для T3c: при новых флагах (xi_single, alive_both_mult, tilt_both_w)
сравнить среднюю награду за шаг для T3b-чекпоинтов: стоит (финал) vs 3 шага+наклон (ck51k).

Без толчка (PUSH_PROB=0), 240 шагов; печатаем средний rew и разбивку по фазам.
"""
import sys, os, json, math
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import numpy as np, torch
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
from track_env import RoxyTrackEnv
from eval_ramp import load_policy
import ppo_capture_step as C


def run(env, pol, steps=240):
    roll = C.CaptureRoll(env, np.random.default_rng(123))
    ob = roll.reset()
    rew = []; alive = []; both = []; single = []
    for k in range(steps):
        with torch.no_grad():
            a = pol(torch.as_tensor(ob[None], dtype=torch.float32)).numpy()[0]
        ob, r, term, trunc, info = roll.step(a)
        rew.append(r)
        alive.append(info['alive'])
        lc, rc = info['lc'], info['rc']
        both.append(bool(lc and rc)); single.append(bool(lc != rc))
        if term or trunc: break
    return dict(n=len(rew), rew_mean=round(float(np.mean(rew)), 3),
                alive=round(float(np.mean(alive)), 2),
                both_frac=round(float(np.mean(both)), 2), single_frac=round(float(np.mean(single)), 2))


def setflags(xi_single=0, alive_both=1.0, tilt_both=0.0, vel_single=1, wvel=0.5):
    C.XI_SINGLE = xi_single; C.ALIVE_BOTH_MULT = alive_both; C.TILT_BOTH_W = tilt_both
    C.VEL_SINGLE = vel_single; C.W_VEL = wvel; C.PUSH_PROB = 0.0


if __name__ == '__main__':
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= .3; r.damper *= .3; r.vest_k *= .3
    out = {}
    for label, (xs, ab, tb) in (('base(T3b)', (0, 1.0, 0.0)), ('T3c', (1, 0.5, 1.0)), ('only_xi_single', (1, 1.0, 0.0))):
        setflags(xi_single=xs, alive_both=ab, tilt_both=tb)
        for f in ('ppo_capture_t3b.pt', 'ppo_capture_t3b_ck51k.pt'):
            pol, _ = load_policy(os.path.join(C.BC, f))
            o = run(env, pol); out['%s|%s' % (label, f)] = o
            print('%-14s %-28s %s' % (label, f, o), flush=True)
    json.dump(out, open(os.path.join(C.BC, 'arith_t3c.json'), 'w'), indent=1)
