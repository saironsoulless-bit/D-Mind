"""reward_v2_arith.py — ЗАДАЧА 0 (блокер): арифметика reward v2 ДО PPO.

Прогон представителей 4 сценариев через ТУ ЖЕ функцию награды, что будет в обучении
(ppo_vel_shape_v2.ShapedRoll), с дефолтными весами v2 и БЕЗ толчков (толчки — шум обучения).

Сценарии (реальные политики, не выдуманные траектории):
  стояние    — zero_work_baked.pt на stand_work_clip_15s (A073 f0 static)  (v≈0, both, tilt 9.6°)
  марш       — recov2_run_ck100k.pt и ppo_vel_shape_3a.pt                  (v≈0, single-support, lift 3.8–5 см)
  качание    — distill_policy.pt на idle A073 (12 c)                       (v≈0, tilt ±1°, lift ~0)
  шаг вперёд — stage2e ck200k / 3p / 3d ck301k / 3e                        (v>0, single, lift, slide разный)

VERDICT: стояние и марш на месте (с vfwd≈0) должны быть НИЖЕ «шага вперёд»;
качание не выше стояния. Если нет — СТОП, пересчёт весов до PPO.
"""
import sys, os, json
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import numpy as np, torch
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
from track_env import RoxyTrackEnv
from eval_vel import load_pol
import ppo_vel_shape_v2 as P

ROOT = os.path.dirname(HERE); BC = os.path.join(ROOT, 'Data', 'bc')
ARCH = os.path.join(os.path.dirname(ROOT), '_archive', 'ROXY_RL_PHASE_20261228', 'Data', 'bc')

TERMS = ('alive', 'r_vel', 'r_up', 'r_gait', 'r_lift', 'r_ds', 'r_shuf', 'r_com', 'r_root_prog',
         'r_lock', 'r_yaw_rate', 'r_stall', 'r_slide', 'r_timing', 'r_tilt')


def w_of(term):
    return {'alive': P.W_ALIVE, 'r_vel': P.W_VEL, 'r_up': P.W_UP, 'r_gait': P.W_GAIT, 'r_lift': P.W_LIFT,
            'r_ds': P.W_DS, 'r_shuf': P.W_SHUF, 'r_com': P.W_COM, 'r_root_prog': P.W_PROG, 'r_lock': P.W_LOCK,
            'r_yaw_rate': P.W_YAW_RATE, 'r_stall': P.W_STALL, 'r_slide': P.W_SLIDE, 'r_timing': P.W_TIMING,
            'r_tilt': 1.0}[term]


def run(env, ckname, clip_key, steps=450, seed=0):
    """clip_key: 'stand' (stand_work_clip_15s) | 'idle' (034550)."""
    path = os.path.join(BC, ckname)
    if not os.path.exists(path):
        path = os.path.join(ARCH, ckname)
    if not os.path.exists(path):
        raise FileNotFoundError(ckname)
    pol, ck = load_pol(path)
    clip = os.path.join(BC, 'stand_work_clip_15s.npz') if clip_key == 'stand' else \
        os.path.join(ROOT, 'Data', 'dataset_v4', 'npz', 'SomaUniform', '034550.npz')
    rows = [{'clip_id': clip_key, 'npz': clip, 'dataset': 'SOMA'}]
    old_push = P.PUSH_ON
    P.PUSH_ON = False                      # арифметика без шума толчков
    try:
        roll = P.ShapedRoll(env, rows, np.random.default_rng(seed)); ob = roll.reset(rows)
        acc = {k: 0.0 for k in TERMS}; tot = 0.0; n = 0
        vv = []; tt = []; lifts = []; sls = []; sing = 0; mov = 0; tmatch = 0; tmatch_n = 0
        per = []
        for k in range(steps):
            with torch.no_grad():
                a = pol(torch.as_tensor(ob[None], dtype=torch.float32)).numpy()[0]
            ob, rew, term, trunc, info = roll.step(np.clip(a, env.lo, env.hi))
            n += 1; tot += rew
            for kk in TERMS: acc[kk] += info.get(kk, 0.0)
            vv.append(info['vprog']); tt.append(info['tilt']); lifts.append(info['foot_h']); sls.append(info['slide_v'])
            if info['lc'] != info['rc']: sing += 1
            mov += 1 if info['moving'] else 0
            if info['moving']: tmatch_n += 1; tmatch += 1 if info['timing_match'] else 0
            if k % 30 == 0: per.append((round(float(info['vprog']), 3), round(float(info['tilt']), 1), round(float(info['foot_h']), 3)))
            if term or trunc: break
    finally:
        P.PUSH_ON = old_push
    weighted = {k: round(w_of(k) * acc[k] / n, 4) for k in TERMS}
    out = dict(ckpt=ckname, clip=clip_key, n=n, surv=round(n / 30.0, 2), rew_mean=round(tot / n, 4),
               vprog_mean=round(float(np.mean(vv)), 3), tilt_mean=round(float(np.mean(tt)), 1),
               lift_max=round(float(np.max(lifts)), 3), slide_mean=round(float(np.mean(sls)), 3),
               single_frac=round(sing / max(1, n), 2), moving_frac=round(mov / max(1, n), 2),
               timing_ok_moving=round(tmatch / max(1, tmatch_n), 2) if tmatch_n else None,
               terms=weighted)
    return out


def main():
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    scen = [
        ('стояние', 'zero_work_baked.pt', 'stand'),
        ('стояние', 'distill_policy.pt', 'stand'),
        ('марш', 'recov2_run_ck100k.pt', 'stand'),
        ('марш', 'ppo_vel_shape_3a.pt', 'stand'),
        ('качание', 'distill_policy.pt', 'idle'),
        ('качание', 'balance_work_baked.pt', 'stand'),
        ('шаг', 'ppo_vel_shape_2e_ck200k.pt', 'stand'),
        ('шаг', 'ppo_vel_shape_3p.pt', 'stand'),
        ('шаг', 'ppo_vel_shape_3d_ck301k.pt', 'stand'),
        ('шаг', 'ppo_vel_shape_3e.pt', 'stand'),
    ]
    res = []
    for name, ck, clip in scen:
        try:
            o = run(env, ck, clip); o['scenario'] = name; res.append(o)
            print('%-9s %-26s %-5s surv %5.2f rew %+.3f | v %+.3f tilt %4.1f single %.2f mov %.2f | %s' % (
                name, ck, clip, o['surv'], o['rew_mean'], o['vprog_mean'], o['tilt_mean'], o['single_frac'],
                o['moving_frac'], ' '.join('%s %+.3f' % (k, v) for k, v in o['terms'].items() if abs(v) > 1e-6)), flush=True)
        except Exception as e:
            print('ERR', name, ck, str(e)[:150])
    json.dump(res, open(os.path.join(BC, 'reward_v2_arith.json'), 'w'), indent=1)
    print('\n=== VERDICT ===')
    by = {}
    for o in res:
        by.setdefault(o['scenario'], []).append(o['rew_mean'])
    for k, v in by.items():
        print('%-9s rew %s' % (k, ['%+.3f' % x for x in v]))


if __name__ == '__main__':
    main()
