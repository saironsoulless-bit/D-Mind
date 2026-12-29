"""probe_capture_slide.py — не купила ли capture-политика выживание скольжением?
Те же 30 сидов (900+e), тот же толчок 8–30 Н·с; меряем slide_v, tilt max, alt, disp.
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


def run(env, actor, e):
    roll = C.CaptureRoll(env, np.random.default_rng(900 + e)); ob = roll.reset()
    p0 = env.d.qpos[[0, 2]].copy(); prev = None
    sl = []; tl = []; n = 0; fell = False
    for k in range(C.EP_CAP):
        with torch.no_grad():
            a = actor(torch.as_tensor(ob[None], dtype=torch.float32)).numpy()[0]
        ob, rew, term, trunc, info = roll.step(a); n += 1
        sl.append(info['slide_v']); tl.append(info['tilt'])
        if term: fell = True; break
        if trunc: break
    return dict(n=n, fell=fell, slide=round(float(np.mean(sl)), 3), tilt_max=round(float(np.max(tl)), 1),
                alt=roll.alt, err=(round(float(np.mean(roll.land_err)), 3) if roll.land_err else None),
                disp=round(float(np.linalg.norm(env.d.qpos[[0, 2]] - p0)), 2))


if __name__ == '__main__':
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= .3; r.damper *= .3; r.vest_k *= .3
    out = {}
    for name, f in (('capture_final', 'ppo_capture_step.pt'), ('baseline_stage2e', 'ppo_vel_shape_2e_ck200k.pt')):
        actor, _ = load_policy(os.path.join(BC, f))
        rows = [run(env, actor, e) for e in range(30)]
        sm = dict(slide_mean=round(float(np.mean([x['slide'] for x in rows])), 3),
                  tilt_max=round(float(np.max([x['tilt_max'] for x in rows])), 1),
                  alt=round(float(np.mean([x['alt'] for x in rows])), 2),
                  disp=round(float(np.mean([x['disp'] for x in rows])), 2),
                  err=(round(float(np.mean([x['err'] for x in rows if x['err'] is not None])), 3) if any(x['err'] is not None for x in rows) else None),
                  n=round(float(np.mean([x['n'] for x in rows])), 1))
        out[name] = sm
        print(name, sm, flush=True)
    json.dump(out, open(os.path.join(BC, 'probe_capture_slide.json'), 'w'), indent=1)
