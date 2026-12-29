"""arith_t3c_episode.py — сравнение СУММАРНОГО return эпизода при T3c-весах:
стоя (t3b final / t3c final, 8 с cap) vs ходьба (stage2e, 4 с, падает).

Per-step арифметика T3c: ходьба .525 > стоя .411 (PASS), но если ходьба живёт 4 с, а стоя 8 с —
эпизодный return большe у стоя. Это объясняет, почему PPO садится в стойку.
"""
import sys, os, json, math
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import numpy as np, torch
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
from track_env import RoxyTrackEnv
from eval_ramp import load_policy
import ppo_capture_step as C

BC = C.BC


def episode(env, pol, steps=240):
    roll = C.CaptureRoll(env, np.random.default_rng(123)); ob = roll.reset()
    tot = 0.0; n = 0
    for k in range(steps):
        with torch.no_grad():
            a = pol(torch.as_tensor(ob[None], dtype=torch.float32)).numpy()[0]
        ob, r, term, trunc, info = roll.step(a); tot += r; n += 1
        if term or trunc: break
    return dict(n=n, ret=round(tot, 2), rew_per_step=round(tot / n, 3))


if __name__ == '__main__':
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= .3; r.damper *= .3; r.vest_k *= .3
    # T3c weights
    C.XI_SINGLE = 1; C.ALIVE_BOTH_MULT = 0.5; C.TILT_BOTH_W = 0.5; C.VEL_SINGLE = 1
    C.W_VEL = 1.5; C.W_DS = 0.25; C.W_STEP = 2.0; C.W_XI = 0.5; C.W_ALT = 0.5; C.PUSH_PROB = 0.0
    out = {}
    for f in ('ppo_capture_t3c.pt', 'ppo_capture_t3c_ck51k.pt', 'ppo_capture_t3b.pt',
              'ppo_vel_shape_2e_ck200k.pt', 'ppo_capture_t2.pt'):
        pol, _ = load_policy(os.path.join(BC, f))
        o = episode(env, pol); out[f] = o
        print('%-30s %s' % (f, o), flush=True)
    json.dump(out, open(os.path.join(BC, 'arith_t3c_episode.json'), 'w'), indent=1)
