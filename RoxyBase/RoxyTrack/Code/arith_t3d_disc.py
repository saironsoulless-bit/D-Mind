"""arith_t3d_disc.py — per-step и ДИСКОНТИРОВАННЫЙ (γ=.99) return эпизода при W_ALIVE=0.
Ищем alive_w, при котором ходьба (stage2e) обгоняет стояние (t3c final / t3b final).
"""
import sys, os, json, itertools
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import numpy as np, torch
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
from track_env import RoxyTrackEnv
from eval_ramp import load_policy
import ppo_capture_step as C

BC = C.BC


def seq_rewards(env, pol, steps=240):
    roll = C.CaptureRoll(env, np.random.default_rng(123)); ob = roll.reset()
    rs = []
    for k in range(steps):
        with torch.no_grad():
            a = pol(torch.as_tensor(ob[None], dtype=torch.float32)).numpy()[0]
        ob, r, term, trunc, info = roll.step(a); rs.append(r)
        if term or trunc: break
    return np.array(rs)


if __name__ == '__main__':
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= .3; r.damper *= .3; r.vest_k *= .3
    C.XI_SINGLE = 1; C.VEL_SINGLE = 1; C.W_VEL = 1.5; C.W_DS = 0.25; C.W_STEP = 2.0; C.W_XI = 0.5; C.W_ALT = 0.5
    C.PUSH_PROB = 0.0; C.TILT_BOTH_W = 0.5; C.ALIVE_BOTH_MULT = 0.5
    pols = {f: load_policy(os.path.join(BC, f))[0] for f in
            ('ppo_capture_t3c.pt', 'ppo_capture_t3b.pt', 'ppo_vel_shape_2e_ck200k.pt', 'ppo_capture_t2.pt')}
    out = {}
    for alive_w in (0.5, 0.25, 0.1, 0.0):
        C.W_ALIVE = alive_w
        rows = {}
        for f, pol in pols.items():
            rs = seq_rewards(env, pol)
            gamma = 0.99
            disc = float(np.sum(rs * gamma ** np.arange(len(rs))))
            rows[f] = dict(rps=round(float(rs.mean()), 3), n=len(rs), disc=round(disc, 2))
        out['alive%.2f' % alive_w] = rows
        print('W_ALIVE %.2f:' % alive_w, {k.split('_')[-1][:14]: (v['rps'], v['n'], v['disc']) for k, v in rows.items()}, flush=True)
    json.dump(out, open(os.path.join(BC, 'arith_t3d_disc.json'), 'w'), indent=1)
