"""probe_push_then_walk.py — теория «толчок-ловля-толчок-ловля»:
если под серией толчков (каждые ~1 с) capture-политика цепляет шаги и едет вперёд —
значит «treadmill толчков» = путь к ходьбе. Меряем: surv, alt, net disp, vfwd, err ξ.
"""
import sys, os, json, math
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
MASS = 96.74


def run(env, pol, J=20.0, interval=36, n=300):
    """interval: кадров между толчками (36=1.2 c), n: до 10 c."""
    env._cache.clear(); env.set_clip(C.CLIP); env.reset(frame=0)
    p0 = env.d.qpos[[0, 2]].copy()
    last = None; seg = 0; alt = 0; pushes = 0
    vv = []; start = 15
    for k in range(n):
        if k >= start and (k - start) % interval == 0:
            env.d.qvel[2] += J / MASS          # толчок вперёд (+z)
            pushes += 1
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi))
        lc, rc = foot_contacts(env)
        s = 'L' if (lc and not rc) else ('R' if (rc and not lc) else None)
        if s is not None:
            if s == last: seg += 1
            else:
                if last is not None and seg > 5: alt += 1
                last = s; seg = 1
        else:
            if last is not None and seg > 5: alt += 1
            last = None; seg = 0
        vv.append(float(env.d.qvel[2]))
        _, quat, tilt, _ = env.model_state()
        if env.d.qpos[1] < .6 or torso_up_y(quat) < .80: break
    disp = float(np.linalg.norm(env.d.qpos[[0, 2]] - p0))
    return dict(n=k + 1, surv=round((k + 1) / 30, 2), alt=alt, disp=round(disp, 2),
                vfwd=round(float(np.mean(vv)), 3), pushes=pushes)


if __name__ == '__main__':
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= .3; r.damper *= .3; r.vest_k *= .3
    out = {}
    for name, f in (('capture_final', 'ppo_capture_step.pt'),):
        pol, _ = load_policy(os.path.join(BC, f))
        for J in (0, 8, 12, 16, 20, 25):
            o = run(env, pol, J=J); out['%s_J%.0f' % (name, J)] = o
            print('%-14s J %4.1f -> %s' % (name, J, o), flush=True)
    json.dump(out, open(os.path.join(BC, 'probe_push_then_walk.json'), 'w'), indent=1)
