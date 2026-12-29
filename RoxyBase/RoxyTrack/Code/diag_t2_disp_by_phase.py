"""diag_t2_disp_by_phase.py — откуда .63 м в свободном ходе T2: из шагов (single-support) или из наклона
на двух стопах? Честный disp = сдвиг root только в кадрах single-support сегментов >5 кадров.
"""
import sys, os, json
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import numpy as np, torch
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
from track_env import RoxyTrackEnv
from ppo_vel import foot_contacts
from ppo_track2 import torso_up_y
from eval_ramp import load_policy
import ppo_capture_step as C

BC = C.BC


def run(env, pol, steps=240):
    env._cache.clear(); env.set_clip(C.CLIP); env.reset(frame=0)
    p0 = env.d.qpos[[0, 2]].copy()
    pos = []; singles = []; ts = []
    n = 0
    for k in range(steps):
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi)); n += 1
        lc, rc = foot_contacts(env)
        singles.append('L' if (lc and not rc) else ('R' if (rc and not lc) else None))
        pos.append(env.d.qpos[[0, 2]].copy()); ts.append(k / 30.0)
        _, quat, tilt, _ = env.model_state()
        if env.d.qpos[1] < .6 or torso_up_y(quat) < .80: break
    pos = np.array(pos)
    # сегменты
    seg_ok = [False] * n; i = 0
    while i < n:
        if singles[i] is None: i += 1; continue
        j = i
        while j < n and singles[j] == singles[i]: j += 1
        if (j - i) > 5:
            for q in range(i, j): seg_ok[q] = True
        i = j
    honest = sum(float(np.linalg.norm(pos[q] - pos[q - 1])) for q in range(1, n) if seg_ok[q])
    disp = float(np.linalg.norm(pos[-1] - pos[0]))
    # где случился основной сдвиг: до/после последнего single-support кадра
    last_sing = max([q for q in range(n) if seg_ok[q]], default=-1)
    z = pos[:, 1] - pos[0, 1]
    return dict(n=n, surv=round(n / 30, 2), disp=round(disp, 2), honest_disp=round(honest, 2),
                disp_after_last_single=round(float(z[-1] - z[last_sing]), 2) if last_sing >= 0 else None,
                last_single_t=round(ts[last_sing], 2) if last_sing >= 0 else None,
                single_frac=round(sum(1 for s in singles if s is not None) / n, 2),
                z_at_last_single=round(float(z[last_sing]), 2) if last_sing >= 0 else None)


if __name__ == '__main__':
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= .3; r.damper *= .3; r.vest_k *= .3
    out = {}
    for f in ('ppo_capture_t2.pt', 'ppo_capture_t2b_ck100k.pt', 'ppo_vel_shape_2e_ck200k.pt'):
        pol, _ = load_policy(os.path.join(BC, f))
        o = run(env, pol); out[f] = o
        print('%-28s %s' % (f, o), flush=True)
    json.dump(out, open(os.path.join(BC, 'diag_t2_disp_by_phase.json'), 'w'), indent=1)
