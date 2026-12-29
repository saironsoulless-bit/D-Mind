"""arith_t3d_alive.py — арифметика T3d: убрать/урезать alive для стояния (vproj≈0).
Сравниваем per-step reward и episode return для: стоя (t3c final, t3b final), наклон (t3c ck51k),
ходьба (stage2e, t2). Конфиг: T3c веса + W_ALIVE=0 (вариант A), alive только single (B).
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


def ep(env, pol, alive_mode, steps=240):
    roll = C.CaptureRoll(env, np.random.default_rng(123)); ob = roll.reset()
    tot = 0.0; n = 0
    for k in range(steps):
        with torch.no_grad():
            a = pol(torch.as_tensor(ob[None], dtype=torch.float32)).numpy()[0]
        ob, r, term, trunc, info = roll.step(a); tot += r; n += 1
        if term or trunc: break
    return round(tot / n, 3), n, round(tot, 2)


if __name__ == '__main__':
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= .3; r.damper *= .3; r.vest_k *= .3
    C.XI_SINGLE = 1; C.VEL_SINGLE = 1; C.W_VEL = 1.5; C.W_DS = 0.25; C.W_STEP = 2.0; C.W_XI = 0.5; C.W_ALT = 0.5
    C.PUSH_PROB = 0.0; C.TILT_BOTH_W = 0.5; C.ALIVE_BOTH_MULT = 0.5
    pols = {}
    for f in ('ppo_capture_t3c.pt', 'ppo_capture_t3c_ck51k.pt', 'ppo_capture_t3b.pt',
              'ppo_vel_shape_2e_ck200k.pt', 'ppo_capture_t2.pt'):
        pols[f] = load_policy(os.path.join(BC, f))[0]
    out = {}
    for alive_w in (0.5, 0.25, 0.0):
        C.W_ALIVE = alive_w
        print('--- W_ALIVE', alive_w)
        for f, pol in pols.items():
            rps, n, rt = ep(env, pol, None)
            out['%s|alive%.2f' % (f, alive_w)] = dict(rps=rps, n=n, ret=rt)
            print('  %-30s rew/step %.3f n %3d ret %.1f' % (f, rps, n, rt), flush=True)
    json.dump(out, open(os.path.join(BC, 'arith_t3d_alive.json'), 'w'), indent=1)
