"""eval_capture_fixed.py — пересчёт метрики этапа 1 с ИСПРАВЛЕННЫМ определением.

БАГ (в ppo_capture_step.eval_capture): `surv_after_push = (not fell) and (n >= T_PUSH+60)` —
требует, чтобы эпизод ДОШЁЛ ДО КОНЦА (не упал вообще), а не «устоял 2 с после толчка».
Правильное определение: n >= T_PUSH + 60 (=75 кадров), независимо от того, упал ли позже.
Дополнительно: reached_cap = n >= 180 (6 с), mean/median n, err.

Здесь пересчитываются все чекпоинты + baseline stage2e на тех же 30 сидах (900+e).
"""
import sys, os, json
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import numpy as np, torch
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
from track_env import RoxyTrackEnv
import ppo_capture_step as C
from eval_ramp import load_policy

BC = C.BC
T_PUSH = C.T_PUSH
TWO_S = T_PUSH + 60          # 75 кадров: 2 с после толчка


def eval_fixed(env, actor, n_ep=30, seed=900):
    env._cache.clear(); env.set_clip(C.CLIP)
    rows = []
    for e in range(n_ep):
        roll = C.CaptureRoll(env, np.random.default_rng(seed + e))
        ob = roll.reset()
        fell = False; n = 0
        for k in range(C.EP_CAP):
            with torch.no_grad():
                a = actor(torch.as_tensor(ob[None], dtype=torch.float32)).numpy()[0]
            ob, rew, term, trunc, info = roll.step(a); n += 1
            if term: fell = True; break
            if trunc: break
        rows.append(dict(ep=e, n=n, fell=fell, surv2s=bool(n >= TWO_S), reached_cap=bool(n >= C.EP_CAP),
                         alt=roll.alt, err=(float(np.mean(roll.land_err)) if roll.land_err else None),
                         J=roll.J, az=round(float(np.degrees(roll.az))), landed=bool(roll.n_land >= 1)))
    ev = dict(n=n_ep,
              surv2s=round(float(np.mean([r['surv2s'] for r in rows])), 3),
              reached_cap=round(float(np.mean([r['reached_cap'] for r in rows])), 3),
              alt_mean=round(float(np.mean([r['alt'] for r in rows])), 2),
              err_mean=(round(float(np.mean([r['err'] for r in rows if r['err'] is not None])), 3) if any(r['err'] is not None for r in rows) else None),
              n_mean=round(float(np.mean([r['n'] for r in rows])), 1),
              n_median=float(np.median([r['n'] for r in rows])),
              fell=round(float(np.mean([r['fell'] for r in rows])), 3))
    return ev, rows


if __name__ == '__main__':
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= .3; r.damper *= .3; r.vest_k *= .3
    res = {}
    files = [('baseline_stage2e', 'ppo_vel_shape_2e_ck200k.pt'),
             ('ck51k', 'ppo_capture_step_ck51k.pt'), ('ck100k', 'ppo_capture_step_ck100k.pt'),
             ('ck151k', 'ppo_capture_step_ck151k.pt'), ('final_198k', 'ppo_capture_step.pt')]
    for name, f in files:
        actor, ck = load_policy(os.path.join(BC, f))
        ev, rows = eval_fixed(env, actor)
        res[name] = dict(ev=ev, rows=rows)
        print('%-17s surv2s %.3f | cap %.3f | alt %.2f | err %s | n mean %.1f med %.0f' % (
            name, ev['surv2s'], ev['reached_cap'], ev['alt_mean'], ev['err_mean'], ev['n_mean'], ev['n_median']), flush=True)
    json.dump(res, open(os.path.join(BC, 'ppo_capture_step_eval_fixed.json'), 'w'), indent=1)
    print('saved ppo_capture_step_eval_fixed.json')
