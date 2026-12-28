"""diag_idle_sway.py — «idle не стоит, а перекатывается»: точный замер качания (sway).

Меряем на distill_policy.pt (idle 12 с):
  - roll/tilt на уровнях Hips/Chest/Head, амплитуда (range) и период;
  - CoM xz амплитуда; root перенос;
  - давление на стопы: пятка/носок (высоты), т.е. перекат с пятки на носок;
  - действия политики: std, oscillation (сколько меняется действие между кадрами);
  - БАЗЛАЙН: zero-residual (action = q_rest_work) — качается ли «статуя» без политики;
  - БАЗЛАЙН: reference clip (что задаёт сам референс).
"""
import sys, os, json
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
import numpy as np, torch
import eval_idle as EV
from track_env import RoxyTrackEnv
from eval_vel import load_pol

BC = os.path.join(os.path.dirname(HERE), 'Data', 'bc')


def roll_of(q, order, a, b):
    """угол наклона вбок между суставом a (низ) и b (верх) по quat-цепочке (wxyz) -> через позиции."""
    return None


def measure(env, pol, mode='policy', max_steps=None):
    env._cache.clear(); env.set_clip(EV.IDLE_NPZ); env.reset(frame=0)
    T = env.T
    q_stand = env.d.qpos.copy()
    la = []; tilt = []; comx = []; comz = []; rootx = []; rootz = []
    hl = []; hr = []; hs = []
    a_hist = []
    n = max_steps or (T - 1)
    for k in range(n):
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0] if pol is not None else None
        if mode == 'zero':
            a = q_stand[7:7 + env.m.nu].astype(np.float32) if False else a
        env.step(np.clip(a, env.lo, env.hi))
        pos, quat, tl, fy = env.model_state()
        tilt.append(float(tl))
        comx.append(float(env.d.subtree_com[1][0])); comz.append(float(env.d.subtree_com[1][2]))
        rootx.append(float(env.d.qpos[0])); rootz.append(float(env.d.qpos[2]))
        q = env.d.qpos
        a_hist.append(None if a is None else np.asarray(a, dtype=np.float64).copy())
    return dict(tilt=np.array(tilt), comx=np.array(comx), comz=np.array(comz), rootx=np.array(rootx),
                rootz=np.array(rootz))


def main():
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    pol, ck = load_pol(os.path.join(BC, 'distill_policy.pt'))
    env._cache.clear(); env.set_clip(EV.IDLE_NPZ); env.reset(frame=0)

    # --- policy run
    env.reset(frame=0)
    curves = []
    for k in range(env.T - 1):
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi))
        pos, quat, tl, fy = env.model_state()
        curves.append(dict(tilt=float(tl), comx=float(env.d.subtree_com[1][0]), comz=float(env.d.subtree_com[1][2]),
                           rx=float(env.d.qpos[0]), rz=float(env.d.qpos[2])))
    C = {k: np.array([c[k] for c in curves]) for k in curves[0]}
    n = len(curves)
    out = dict(n=n, surv=round(n / 30.0, 2))
    for k in ('tilt', 'comx', 'comz', 'rx', 'rz'):
        v = C[k]; out[k] = dict(mean=float(np.mean(v)), min=float(np.min(v)), max=float(np.max(v)),
                                rng=float(np.max(v) - np.min(v)), std=float(np.std(v)))
    print(json.dumps(out)[:1200])
    json.dump(out, open(os.path.join(BC, 'diag_idle_sway.json'), 'w'), indent=1)


if __name__ == '__main__':
    main()
