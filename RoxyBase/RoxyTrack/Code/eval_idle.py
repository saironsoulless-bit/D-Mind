"""eval_idle.py — оценка трекинга idle-клипа (neutral_idle_loop_001/A073, 362 кадра).

Метрики (idle-режим, как walk в eval_ramp, но таргет — петля idle):
- idle_survival (полный клип ~12.03 с = 361 шаг), MPJPE, ncon, flight, tilt, margin (support)
- root_disp_policy vs ref (петля ~0 → смотрим «трейл root не вбок»), cos не определён при ref_disp~0
- idle_track_ok: surv >= 1.5 s & mpjpe <= 0.15 & ncon>=5 (стопы в контакте)
"""
import sys, json, os, numpy as np, torch
sys.path.insert(0, r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from eval_ramp import torso_up_y
from balance_work import support_margin

ROOT = r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'
BC = os.path.join(ROOT, 'Data', 'bc')
IDLE_NPZ = os.path.join(ROOT, 'Data', 'dataset_v4', 'nPZ', 'SomaUniform', '034550.npz')
IDLE_NPZ = os.path.join(ROOT, 'Data', 'dataset_v4', 'npz', 'SomaUniform', '034550.npz')
ET_H, ET_TILT = 0.6, 0.8


def run_idle_episode(env, pol, frame0=0, max_steps=900, agg=None):
    """Один эпизод idle с кадра frame0 до конца клипа (или падения). Возвращает dict метрик."""
    env._cache.clear(); env.set_clip(IDLE_NPZ)
    T = env.T
    env.reset(frame=int(frame0))
    mp = []; nc = []; nr = []; tl = []; mgs = []; hs = []
    pos0 = env.d.qpos[[0, 2]].copy()
    for k in range(max_steps):
        t = min(env.frame, T - 1)
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi))
        t = min(env.frame, T - 1)
        pos, quat, tilt, fy = env.model_state(); rpos, _, _, _ = env.ref_state(t)
        mp.append(float(np.linalg.norm(pos - rpos, axis=1).mean()))
        nc.append(env.policy_ncon()); nr.append(env.ref_ncon(t)); tl.append(float(tilt))
        mgs.append(support_margin(env)); hs.append(float(env.d.qpos[1]))
        if float(env.d.qpos[1]) < ET_H or torso_up_y(quat) < ET_TILT or mp[-1] > 0.8:
            break
        if env.frame >= T - 1:
            break
    n = len(mp)
    dxp = env.d.qpos[[0, 2]] - pos0
    rt = min(env.frame, T - 1)
    rx = env.Q[rt][[0, 2]] - env.Q[int(frame0)][[0, 2]]
    return dict(steps=n, surv_s=round(n / 30.0, 2), mpjpe=round(float(np.mean(mp)), 3) if n else None,
                flight=round(float(np.mean(np.array(nc) == 0)), 3) if n else None,
                ncon_pol=round(float(np.mean(nc)), 2) if n else None,
                tilt_mean=round(float(np.mean(tl)), 2) if n else None,
                margin_mean=round(float(np.mean(mgs)), 4) if n else None,
                margin_min=round(float(np.min(mgs)), 4) if n else None,
                root_disp=round(float(np.linalg.norm(dxp)), 3),
                ref_disp=round(float(np.linalg.norm(rx)), 3),
                h_end=round(float(hs[-1]), 3) if n else None)


def eval_idle(env, pol, n_ep=50, seed=7, full_clip=False):
    """50 эпизодов со случайных стартов (или весь клип от f0)."""
    rng = np.random.default_rng(seed)
    env._cache.clear(); env.set_clip(IDLE_NPZ); T = env.T
    eps = []
    for e in range(n_ep):
        f0 = 0 if (full_clip or e == 0) else int(rng.integers(0, max(1, T - 2)))
        eps.append(run_idle_episode(env, pol, frame0=f0))
    import numpy as _np
    sv = _np.array([x['surv_s'] for x in eps]); mpj = _np.array([x['mpjpe'] for x in eps]); nc = _np.array([x['ncon_pol'] for x in eps])
    ok = [x for x in eps if x['surv_s'] >= 1.5 and x['mpjpe'] <= 0.15 and (x['ncon_pol'] or 0) >= 5.0]
    return dict(n_ep=n_ep, surv_mean=round(float(sv.mean()), 2), surv_std=round(float(sv.std()), 2),
                mpjpe_mean=round(float(mpj.mean()), 3), mpjpe_p50=round(float(_np.median(mpj)), 3),
                ncon_mean=round(float(nc.mean()), 2),
                idle_track_ok=round(len(ok) / len(eps), 2),
                full_clip_from_f0=eps[0],
                per_ep=eps)


if __name__ == '__main__':
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    from eval_ramp import load_policy, eval_set, eval_stand_work
    import argparse
    ap = argparse.ArgumentParser()
    ap.add_argument('ckpt', nargs='+')
    ap.add_argument('--n_ep', type=int, default=50)
    ap.add_argument('--out', default='')
    a = ap.parse_args()
    cands = json.load(open(os.path.join(BC, 'stable_candidates_v2.json'), encoding='utf-8'))['selected_clips']
    res = {}
    for cp in a.ckpt:
        pol, ck = load_policy(cp)
        ev = eval_set(env, pol, cands, n_ep=a.n_ep)
        st = eval_stand_work(env, pol, n_ep=a.n_ep)
        idle = eval_idle(env, pol, n_ep=a.n_ep)
        s = ev['summary']
        print('== %s' % os.path.basename(cp))
        print('  WALKING %.3f guard %.3f gait %.3f surv %.2f±%.2f MPJPE %.3f flight %.3f frozen %d' % (
            s['walking_survival'], s['walking_survival_guard'], s.get('gait_cycle_frac', -1), s['surv_mean'], s['surv_std'],
            s['mpjpe_mean'], s['flight_mean'], s['frozen_episodes']))
        print('  STAND_work %.2f±%.2f frac>=4 %.2f dev %.5f' % (st['surv_mean'], st['surv_std'], st['frac_ge_4s'], st['dev_sq']))
        print('  IDLE surv %.2f±%.2f MPJPE %.3f (p50 %.3f) ncon %.2f idle_track_ok %.2f | full clip f0: %s' % (
            idle['surv_mean'], idle['surv_std'], idle['mpjpe_mean'], idle['mpjpe_p50'], idle['ncon_mean'],
            idle['idle_track_ok'], idle['full_clip_from_f0']))
        res[os.path.basename(cp)] = dict(walk=ev, stand=st, idle=idle)
    if a.out:
        json.dump(res, open(a.out, 'w'), indent=1)
