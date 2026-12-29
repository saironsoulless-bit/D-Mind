"""arith_t3c_search.py — сырые термы (включая r_lean, alive_both) для 4 политик и подбор весов T3c.

Политики: standing=t3b финал, leaning=t3b ck51k, walking=stage2e, walking2=t2.
Флаги: xi_single=1, vel_single=1 (T3c base). Ищем веса так, чтобы walking > standing и > leaning.
"""
import sys, os, json, math, itertools
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import numpy as np, torch
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
from track_env import RoxyTrackEnv
from eval_ramp import load_policy
import ppo_capture_step as C

BC = C.BC


def raw_stats(env, pol, alive_both=1.0):
    C.XI_SINGLE = 1; C.ALIVE_BOTH_MULT = alive_both; C.TILT_BOTH_W = 0.0
    C.VEL_SINGLE = 1; C.W_VEL = 1.0; C.PUSH_PROB = 0.0
    roll = C.CaptureRoll(env, np.random.default_rng(123)); ob = roll.reset()
    acc = {k: 0.0 for k in ('alive', 'alive_both', 'r_step', 'r_xi', 'r_vel', 'r_slide', 'tilt', 'r_ds', 'r_lean', 'alt', 'n')}
    prev_alt = 0
    for k in range(240):
        with torch.no_grad():
            a = pol(torch.as_tensor(ob[None], dtype=torch.float32)).numpy()[0]
        ob, r, term, trunc, info = roll.step(a)
        lc, rc = info['lc'], info['rc']; both = lc and rc
        alive = info['alive']
        acc['alive'] += alive * (alive_both if (both and float(env.d.qvel[2]) > 0.05) else 1.0)
        acc['alive_both'] += alive * (1.0 if (both and float(env.d.qvel[2]) > 0.05) else 0.0)
        acc['r_step'] += info['r_step']; acc['r_xi'] += info['r_xi']; acc['r_vel'] += info.get('r_vel', 0.0)
        acc['r_slide'] += info['r_slide']; acc['tilt'] += float(info['tilt'])
        acc['r_ds'] += (1.0 if (both and float(env.d.qvel[2]) > 0.1) else 0.0)
        acc['r_lean'] += (min(1.0, (float(info['tilt']) - 15.0) / 30.0) if (both and float(env.d.qvel[2]) > 0.05 and float(info['tilt']) > 15.0) else 0.0)
        if info['alt'] > prev_alt: acc['alt'] += info['alt'] - prev_alt
        prev_alt = info['alt']
        acc['n'] += 1
        if term or trunc: break
    n = int(acc['n'])
    return {k: (v / n if k != 'n' else v) for k, v in acc.items()}


if __name__ == '__main__':
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= .3; r.damper *= .3; r.vest_k *= .3
    out = {}
    files = ('ppo_capture_t3b.pt', 'ppo_capture_t3b_ck51k.pt', 'ppo_vel_shape_2e_ck200k.pt', 'ppo_capture_t2.pt')
    for f in files:
        pol, _ = load_policy(os.path.join(BC, f))
        out[f] = raw_stats(env, pol)
        print('%-30s %s' % (f, {k: round(float(v), 3) for k, v in out[f].items() if k != 'n'}), flush=True)
    json.dump(out, open(os.path.join(BC, 'arith_t3c_rawstats.json'), 'w'), indent=1)
