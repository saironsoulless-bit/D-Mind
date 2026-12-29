"""arith_t3c_grid.py — сырые термы (unweighted) для 4 политик + подбор весов T3c.

Политики: standing (t3b final), leaning (t3b ck51k), walking (stage2e), walking2 (t2).
Термы: alive (eff), r_step, r_xi, r_slide, r_vel, r_ds, r_tilt, alt.
Ищем веса: walking > standing и walking > leaning.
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


def raw_terms(env, pol, flags):
    xi_single, alive_both, tilt_both, vel_single, wvel = flags
    C.XI_SINGLE = xi_single; C.ALIVE_BOTH_MULT = alive_both; C.TILT_BOTH_W = tilt_both
    C.VEL_SINGLE = vel_single; C.W_VEL = wvel; C.PUSH_PROB = 0.0
    roll = C.CaptureRoll(env, np.random.default_rng(123)); ob = roll.reset()
    acc = dict(rew=0.0, r_step=0.0, r_xi=0.0, r_slide=0.0, r_vel=0.0, r_ds=0.0, r_tilt=0.0, alive=0.0, alt=0.0,
               alive_eff=0.0, n=0)
    for k in range(240):
        with torch.no_grad():
            a = pol(torch.as_tensor(ob[None], dtype=torch.float32)).numpy()[0]
        ob, r, term, trunc, info = roll.step(a)
        acc['rew'] += r; acc['r_step'] += info['r_step']; acc['r_xi'] += info['r_xi']
        acc['r_slide'] += info['r_slide']; acc['r_vel'] += info.get('r_vel', 0.0)
        acc['r_tilt'] += -C.W_TILT * info['tilt'] / 60.0
        acc['alive'] += info['alive']
        acc['n'] += 1
        if term or trunc: break
    n = acc['n']
    return {k: (v / n if k != 'n' else v) for k, v in acc.items()}


if __name__ == '__main__':
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= .3; r.damper *= .3; r.vest_k *= .3
    # flags A: T3c as patched (xi_single1, alive_both .5, tilt_both 1, vel_single1, wvel .5)
    for flagname, flags in (('T3c', (1, 0.5, 1.0, 1, 0.5)), ('T3c_noalive', (1, 1.0, 1.0, 1, 0.5))):
        out = {}
        for f in ('ppo_capture_t3b.pt', 'ppo_capture_t3b_ck51k.pt', 'ppo_vel_shape_2e_ck200k.pt', 'ppo_capture_t2.pt'):
            pol, _ = load_policy(os.path.join(BC, f))
            out[f] = raw_terms(env, pol, flags)
            print('%-12s %-30s %s' % (flagname, f, {k: round(float(v), 3) for k, v in out[f].items() if k != 'n'}), flush=True)
        json.dump(out, open(os.path.join(BC, 'arith_t3c_terms_%s.json' % flagname), 'w'), indent=1)
