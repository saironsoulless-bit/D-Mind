"""arith_t3c_terms.py — разбивка награды T3c по термам: стоя (T3b final) vs ходьба (stage2e)."""
import sys, os, json, math
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import numpy as np, torch
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
from track_env import RoxyTrackEnv
from eval_ramp import load_policy
import ppo_capture_step as C


def run(env, pol, steps=240):
    roll = C.CaptureRoll(env, np.random.default_rng(123)); ob = roll.reset()
    acc = dict(rew=0.0, r_step=0.0, r_xi=0.0, r_slide=0.0, r_vel=0.0, r_ds=0.0, r_tilt=0.0, alt=0.0)
    n = 0; alive = 0.0; both = 0; single = 0
    for k in range(steps):
        with torch.no_grad():
            a = pol(torch.as_tensor(ob[None], dtype=torch.float32)).numpy()[0]
        ob, r, term, trunc, info = roll.step(a); n += 1
        acc['rew'] += r
        acc['r_step'] += C.W_STEP * info['r_step']
        acc['r_xi'] += C.W_XI * info['r_xi']
        acc['r_slide'] += C.W_SLIDE * info['r_slide']
        acc['r_vel'] += C.W_VEL * info.get('r_vel', 0.0)
        acc['r_tilt'] += -C.W_TILT * info['tilt'] / 60.0
        acc['alt'] += C.W_ALT if info['alt'] > getattr(run, 'prev', 0) else 0.0
        run.prev = info['alt']
        alive += info['alive']; both += 1 if (info['lc'] and info['rc']) else 0
        single += 1 if (info['lc'] != info['rc']) else 0
        if term or trunc: break
    out = {k: round(v / max(1, n), 3) for k, v in acc.items()}
    out.update(n=n, alive=round(alive / n, 2), both_frac=round(both / n, 2), single_frac=round(single / n, 2))
    return out


if __name__ == '__main__':
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= .3; r.damper *= .3; r.vest_k *= .3
    C.XI_SINGLE = 1; C.ALIVE_BOTH_MULT = 0.5; C.TILT_BOTH_W = 1.0; C.VEL_SINGLE = 1; C.W_VEL = 0.5; C.PUSH_PROB = 0.0
    for f in ('ppo_capture_t3b.pt', 'ppo_vel_shape_2e_ck200k.pt'):
        pol, _ = load_policy(os.path.join(C.BC, f))
        run.prev = 0
        print('%-30s %s' % (f, run(env, pol)), flush=True)
