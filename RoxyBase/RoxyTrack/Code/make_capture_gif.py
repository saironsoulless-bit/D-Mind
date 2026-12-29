"""make_capture_gif.py — GIF одного выжившего эпизода capture-step (или лучшего по err)."""
import sys, os, json
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import numpy as np, torch, math
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
from track_env import RoxyTrackEnv
import ppo_capture_step as C
from eval_ramp import load_policy
from ppo_vel import yaw_of

BC = C.BC


def record(env, actor, seed, max_steps=None):
    roll = C.CaptureRoll(env, np.random.default_rng(seed))
    ob = roll.reset()
    frames = []; altseq = []
    n = max_steps or C.EP_CAP
    for k in range(n):
        with torch.no_grad():
            a = actor(torch.as_tensor(ob[None], dtype=torch.float32)).numpy()[0]
        ob, rew, term, trunc, info = roll.step(a)
        pos, quat, tilt, _ = env.model_state()
        frames.append((np.asarray(pos).copy(), np.asarray(quat).copy(), env.d.qpos[0:3].copy(),
                       float(env.d.qpos[1]), int(env.policy_ncon()), float(env.d.qpos[2]), float(tilt),
                       int(roll.alt), bool(info['alive'])))
        if term or trunc: break
    return roll, frames


if __name__ == '__main__':
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= .3; r.damper *= .3; r.vest_k *= .3
    actor, ck = load_policy(os.path.join(BC, 'ppo_capture_step.pt'))
    # лучший (по err) выживший: J из eval_ep
    e = json.load(open(os.path.join(BC, 'ppo_capture_step_eval_ep.json')))
    cand = [x for x in e if x['surv_after_push']]
    best = min(cand, key=lambda x: x['err'] if x['err'] else 9)
    seed = 900 + best['ep']
    roll, frames = record(env, actor, seed)
    print('seed', seed, 'ep', best['ep'], 'n', len(frames), 'alt', roll.alt, 'err', best['err'], 'J', roll.J)
    import make_v2_gif as G
    ep = dict(frames=frames, surv=len(frames) / 30.0, vfwd=float(np.mean([f[5] for f in frames])), disp=0.0)
    G.export_gif('gif_capture_step_best', 'ppo_capture_step.pt', 198656, ep, best['ep'],
                 caption='capture-step push J=%.0f' % roll.J)
