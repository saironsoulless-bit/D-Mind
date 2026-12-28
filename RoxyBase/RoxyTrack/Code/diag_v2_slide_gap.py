"""diag_v2_slide_gap.py — почему slide_v в обучении ~0.5, а в eval ~0.09: детерминированная политика vs сэмплинг σ=.04."""
import sys, os, json
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import numpy as np, torch
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
from track_env import RoxyTrackEnv
from eval_vel import load_pol
import ppo_vel_shape_v2 as P

BC = os.path.join(os.path.dirname(HERE), 'Data', 'bc')
CLIP = os.path.join(BC, 'stand_work_clip_15s.npz')


def run(env, ck, noise=0.0, seed=0, steps=450):
    pol, c = load_pol(os.path.join(BC, ck))
    rows = [{'clip_id': 'stand', 'npz': CLIP, 'dataset': 'SOMA'}]
    P.PUSH_ON = False
    rng = np.random.default_rng(seed)
    roll = P.ShapedRoll(env, rows, rng); ob = roll.reset(rows)
    sl = []; vv = []; alt = []; tilt = []; n = 0
    for k in range(steps):
        with torch.no_grad():
            a = pol(torch.as_tensor(ob[None], dtype=torch.float32)).numpy()[0]
        if noise > 0:
            a = a + rng.normal(0, noise, a.shape)
        ob, rew, term, trunc, info = roll.step(np.clip(a, env.lo, env.hi))
        sl.append(info['slide_v']); vv.append(info['vprog']); tilt.append(info['tilt']); n += 1
        if term or trunc: break
    return dict(ck=ck, noise=noise, n=n, surv=round(n / 30, 2), slide_mean=round(float(np.mean(sl)), 3),
                vfwd=round(float(np.mean(vv)), 3), tilt_max=round(max(tilt), 1), alt=roll.n_alt_filt)


if __name__ == '__main__':
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    for ck in ('ppo_vel_shape_v2_ck401k.pt',):
        for noise in (0.0, 0.04):
            for sd in (0, 1, 2):
                print(run(env, ck, noise, sd), flush=True)
