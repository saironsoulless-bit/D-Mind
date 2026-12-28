"""reward_v2_weight_search11.py — пересчёт весов с УЧЁТОМ контрпримера 3f (марш на месте).

Проблема: при мгновенной маске |vprog|<.1 политика-топтание 3f (vmean .004, |v| .26, single .67,
lift .049) получает > «шага». Реальные «шаги» (2e, 3p, 3d) должны быть выше и стояния, и 3f.

Сырые термы: Data/bc/reward_v2_arith_reweight.json (10 сцен) + reward_v2_arith_sway_reps.json.
Ищем веса (все, кроме структуры v2: mask/linear/prob/timing/push фиксированы) с:
  min(step) > max(stand, march, 3f, sway); sway <= stand (мягко).
"""
import json, os
import numpy as np

rng = np.random.default_rng(7)
BC = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'Data', 'bc')
J = json.load(open(os.path.join(BC, 'reward_v2_arith_reweight.json')))
REW = J['weights']; res = J['results']
sway = json.load(open(os.path.join(BC, 'reward_v2_arith_sway_reps.json')))
allr = res + sway
TERMS = ['alive', 'r_vel', 'r_up', 'r_gait', 'r_lift', 'r_ds', 'r_shuf', 'r_com', 'r_root_prog', 'r_lock',
         'r_yaw_rate', 'r_stall', 'r_slide', 'r_timing', 'r_tilt']
raw = [{k: (o['terms'][k] / REW[k] if REW[k] else 0.0) for k in TERMS} for o in allr]
ck = [o['ckpt'] for o in allr]; sc = [o['scenario'] for o in allr]

STAND = [i for i in range(len(allr)) if sc[i] == 'стояние']
MARCH = [i for i in range(len(allr)) if sc[i] == 'марш']
STEP = [i for i in range(len(allr)) if sc[i] == 'шаг' and ck[i] not in ('ppo_vel_shape_3e.pt', 'ppo_vel_shape_3e_ck301k.pt')]
SWAY = [i for i in range(len(allr)) if sc[i] == 'качание' and i not in STEP]


def tot(w, i):
    return sum(w[k] * raw[i][k] for k in TERMS)


best = None
for trial in range(400000):
    w = {'alive': 0.5, 'r_ds': 0.4, 'r_stall': 0.0}
    w['r_vel'] = float(rng.choice([1.0, 1.5, 2.0, 2.5]))
    w['r_up'] = float(rng.choice([0.05, 0.1, 0.2, 0.3]))
    w['r_gait'] = float(rng.choice([0.4, 1.0, 1.5, 2.0, 3.0]))
    w['r_lift'] = float(rng.choice([1.0, 1.5, 2.0, 3.0, 4.0]))
    w['r_com'] = float(rng.choice([0.0, 0.25, 0.5]))
    w['r_lock'] = float(rng.choice([0.0, 0.2, 0.4, 0.6]))
    w['r_root_prog'] = float(rng.choice([0.0, 0.4, 0.8, 1.5]))
    w['r_yaw_rate'] = float(rng.choice([0.15, 0.3, 0.6]))
    w['r_shuf'] = float(rng.choice([0.25, 0.5, 1.0]))
    w['r_slide'] = float(rng.choice([0.8, 1.5, 2.5, 4.0]))
    w['r_timing'] = float(rng.choice([0.0, 0.5, 1.0]))
    w['r_tilt'] = 1.0
    t = [tot(w, i) for i in range(len(allr))]
    st = max(t[i] for i in STAND); mr = max(t[i] for i in MARCH); sw = max(t[i] for i in SWAY); sp = min(t[i] for i in STEP)
    if sp > max(st, mr, sw):
        dev = (abs(w['r_vel'] - 1) + abs(w['r_up'] - .1) + abs(w['r_gait'] - .4) + abs(w['r_lift'] - 1.7) +
               abs(w['r_com'] - .5) + abs(w['r_lock'] - .6) + abs(w['r_root_prog'] - .4) +
               abs(w['r_slide'] - .8) + abs(w['r_shuf'] - .25) + abs(w['r_yaw_rate'] - .15) + abs(w['r_timing'] - 1.0))
        score = (sp - max(st, mr, sw)) - 0.01 * dev
        if best is None or score > best[0]:
            best = (score, w, t, st, mr, sw, sp, dev)

if best is None:
    print('NO FEASIBLE with 3f included'); raise SystemExit(0)
score, w, t, st, mr, sw, sp, dev = best
print('gap %.3f dev %.1f' % (score, dev))
print('weights:', {k: round(w[k], 2) for k in w})
print('stand %.3f march %.3f sway %.3f step %.3f' % (st, mr, sw, sp))
for i in range(len(allr)):
    print('  %-32s %-8s %+.3f' % (ck[i], sc[i], t[i]))
json.dump({'weights': w, 'gap': sp - max(st, mr, sw), 'verdict': 'PASS incl. 3f march-in-place',
           'totals': {ck[i] + '|' + sc[i]: float(t[i]) for i in range(len(allr))}},
          open(os.path.join(BC, 'reward_v2_arith_final_weights.json'), 'w', encoding='utf-8'), indent=1)
