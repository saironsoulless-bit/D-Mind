"""eval_phase_long.py — длинная (15 с, cap 450) оценка phase-based политики на стойке.

Метрики: surv, vfwd, dist, tilt, альтернации (шаги), lift, phase_corr (совпадение с расписанием), both-доля.
"""
import sys, os
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
import numpy as np
import torch
from track_env import RoxyTrackEnv
from eval_vel import load_pol
from eval_shape_sole import foot_heights
from ppo_vel import foot_contacts, yaw_of

BC = os.path.join(os.path.dirname(HERE), 'Data', 'bc')
T = 1.0


def main(ckpt, steps=450):
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    pol, ck = load_pol(ckpt)
    env._cache.clear(); env.set_clip(os.path.join(BC, 'stand_work_clip_15s.npz')); env.reset(frame=0)
    vv = []; tt = []; ll = []; alt = 0; last = None; both = 0; pc = []; dist0 = env.d.qpos[[0, 2]].copy()
    n = 0
    for k in range(steps):
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi))
        hl, hr = foot_heights(env); ll.append(max(hl, hr))
        _, quat, tilt, _ = env.model_state(); tt.append(float(tilt))
        yaw = yaw_of(env.d.qpos[3:7])
        vv.append(float(env.d.qvel[0]) * np.sin(yaw) + float(env.d.qvel[2]) * np.cos(yaw))
        lc, rc = foot_contacts(env)
        if lc and rc: both += 1
        s = 'L' if (lc and not rc) else ('R' if (rc and not lc) else None)
        if s is not None and last is not None and s != last: alt += 1
        if s is not None: last = s
        ph = (k / 30.0) % T / T
        expect = 'L' if ph < 0.5 else 'R'
        pc.append(1.0 if s == expect else 0.0)
        n += 1
        if env.d.qpos[1] < 0.6 or float(tilt) >= 25.0: break
    dist = float(np.linalg.norm(env.d.qpos[[0, 2]] - dist0))
    print('%-32s surv %5.2f | vfwd %+.3f | dist %.3f | tilt %.1f | alt %2d | lift %.3f | phase_corr %.2f | both %d/%d' % (
        os.path.basename(ckpt), n / 30.0, float(np.mean(vv)), dist, float(np.mean(tt)), alt, float(np.max(ll)),
        float(np.mean(pc)), both, n))


if __name__ == '__main__':
    for p in sys.argv[1:]:
        main(p)
