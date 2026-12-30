"""diag_statue_reward.py — сколько награды получает «статуя» в T3d-конфиге и за что.
Считаем пошагово компоненты награды для t3d финала (statue) и для oracle-шага (реальный swing).
"""
import sys, os, json, math
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import numpy as np, torch
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
from track_env import RoxyTrackEnv
from eval_ramp import load_policy
from ppo_vel import foot_contacts
import ppo_capture_step as C
import diag_xi_capture as DX

BC = C.BC


def statue_reward(env, pol):
    env._cache.clear(); env.set_clip(C.CLIP); env.reset(frame=0)
    prev = None
    acc = dict(r_step=0.0, r_xi=0.0, r_alt=0.0, n_land=0, err=[]); n = 0
    for k in range(240):
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi)); n += 1
        lc, rc = foot_contacts(env)
        if prev is not None:
            for sd, now, was in (('L', lc, prev[0]), ('R', rc, prev[1])):
                if now and not was:
                    xi, mxi, _, _ = C._xi(env)
                    fc = DX.foot_center(env, sd)
                    e = float(np.linalg.norm(xi - fc))
                    acc['err'].append(e); acc['n_land'] += 1
                    acc['r_step'] += float(np.exp(-(e ** 2) / (2 * 0.15 ** 2)))
                    acc['r_xi'] += 1.0 if mxi > 0 else 0.0
        prev = (lc, rc)
        if env.d.qpos[1] < .6: break
    return dict(n=n, n_land=acc['n_land'], r_step_mean=round(acc['r_step'] / n, 4),
                err_mean=(round(float(np.mean(acc['err'])), 3) if acc['err'] else None))


if __name__ == '__main__':
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= .3; r.damper *= .3; r.vest_k *= .3
    for f in ('ppo_capture_t3d.pt', 'ppo_capture_t3c.pt'):
        pol, _ = load_policy(os.path.join(BC, f))
        print(f, statue_reward(env, pol), flush=True)
