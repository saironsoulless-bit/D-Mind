"""probe_capture_noise.py — держится ли capture-навык под шумом действия σ=.04?
В v2 шум обучения .04 давал slide .5 при детерминированном .09 — т.е. eval и train видели
разную политику. Здесь: те же 30 эпизодов толчка, детерминированно vs +N(0,.04).
"""
import sys, os, json
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import numpy as np, torch
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
from track_env import RoxyTrackEnv
from eval_ramp import load_policy
import ppo_capture_step as C

BC = C.BC


def run(env, actor, e, noise=0.0):
    rng = np.random.default_rng(900 + e)
    roll = C.CaptureRoll(env, rng); ob = roll.reset()
    n = 0; sl = []; tl = []; fell = False
    for k in range(C.EP_CAP):
        with torch.no_grad():
            a = actor(torch.as_tensor(ob[None], dtype=torch.float32)).numpy()[0]
        if noise > 0:
            a = a + rng.normal(0, noise, a.shape)
        ob, rew, term, trunc, info = roll.step(a); n += 1
        sl.append(info['slide_v']); tl.append(info['tilt'])
        if term: fell = True; break
        if trunc: break
    return dict(n=n, fell=fell, slide=round(float(np.mean(sl)), 3), tilt_max=round(float(np.max(tl)), 1),
                alt=roll.alt, err=(round(float(np.mean(roll.land_err)), 3) if roll.land_err else None))


if __name__ == '__main__':
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= .3; r.damper *= .3; r.vest_k *= .3
    out = {}
    for name, f in (('capture_final', 'ppo_capture_step.pt'), ('baseline_stage2e', 'ppo_vel_shape_2e_ck200k.pt')):
        actor, _ = load_policy(os.path.join(BC, f))
        for noise in (0.0, 0.04):
            rows = [run(env, actor, e, noise) for e in range(30)]
            sm = dict(noise=noise, surv2s=round(float(np.mean([x['n'] >= C.T_PUSH + 60 for x in rows])), 2),
                      n_mean=round(float(np.mean([x['n'] for x in rows])), 1),
                      slide=round(float(np.mean([x['slide'] for x in rows])), 3),
                      alt=round(float(np.mean([x['alt'] for x in rows])), 2),
                      err=(round(float(np.mean([x['err'] for x in rows if x['err'] is not None])), 3) if any(x['err'] is not None for x in rows) else None))
            out['%s_noise%.2f' % (name, noise)] = sm
            print(name, sm, flush=True)
    json.dump(out, open(os.path.join(BC, 'probe_capture_noise.json'), 'w'), indent=1)
