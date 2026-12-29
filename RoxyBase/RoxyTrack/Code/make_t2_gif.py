"""make_t2_gif.py — GIF добровольного шага T2b ck100k без толчка (и с толчком для сравнения)."""
import sys, os, json
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import numpy as np, torch
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
from track_env import RoxyTrackEnv
from ppo_vel import foot_contacts, yaw_of
from ppo_track2 import torso_up_y
from eval_ramp import load_policy
import ppo_capture_step as C

BC = C.BC


def frames_nopush(env, pol, max_steps=240):
    env._cache.clear(); env.set_clip(C.CLIP); env.reset(frame=0)
    fr = []; n = 0
    for k in range(max_steps):
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi)); n += 1
        pos, quat, tilt, _ = env.model_state()
        fr.append((np.asarray(pos).copy(), np.asarray(quat).copy(), env.d.qpos[0:3].copy(),
                   float(env.d.qpos[1]), int(env.policy_ncon()), float(env.d.qvel[2]), float(tilt), 0, True))
        if env.d.qpos[1] < .6 or torso_up_y(quat) < .80: break
    return fr, n


if __name__ == '__main__':
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= .3; r.damper *= .3; r.vest_k *= .3
    pol, _ = load_policy(os.path.join(BC, 'ppo_capture_t2b_ck100k.pt'))
    fr, n = frames_nopush(env, pol)
    print('frames', n, 'disp', float(np.linalg.norm(env.d.qpos[[0, 2]] - 0)))
    import make_v2_gif as G
    ep = dict(frames=fr, surv=len(fr) / 30.0, vfwd=float(np.mean([f[5] for f in fr])), disp=0.0)
    G.export_gif('gif_capture_t2b_nopush', 'ppo_capture_t2b_ck100k.pt', 100352, ep, 0,
                 caption='T2b ck100k NO PUSH (voluntary)')
