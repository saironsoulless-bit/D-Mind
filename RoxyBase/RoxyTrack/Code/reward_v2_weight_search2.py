"""reward_v2_weight_search2.py — поиск весов v2 после СТОП-арифметики.

Сырые per-frame средние термов — из reward_v2_arith.json.
Кандидаты «шага»: 2e ck200k, 3p, 3d ck301k (реальные forward-шаги, vfwd .12-.64, single .5-.8, lift .04-.17).
3e — «кручение/скольжение» (не шаг: vfwd mean −.058, slide 1.396, yaw ±) → сценарий «качание».
«марш»: recov2 ck100k, 3a. «качание»: distill idle, balance, 3e. «стояние»: zero_work, distill stand.

Меняем ТОЛЬКО веса (структура v2 — mask/linear/prob-term/timing/push — фиксирована):
  W_VEL, W_GAIT, W_LIFT, W_COM, W_LOCK (или mask lock по |vprog|), W_PROG, W_UP, W_ALIVE.
"""
import json, os, itertools
import numpy as np

BC = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'Data', 'bc')  # .../Data/bc
A = os.path.join(BC, 'reward_v2_arith.json')
W0 = {'alive': 0.5, 'r_vel': 1.0, 'r_up': 0.3, 'r_gait': 1.0, 'r_lift': 1.5, 'r_ds': 0.4, 'r_shuf': 0.25,
      'r_com': 0.5, 'r_root_prog': 0.4, 'r_lock': 0.6, 'r_yaw_rate': 0.15, 'r_stall': 0.0, 'r_slide': 0.8,
      'r_timing': 1.0, 'r_tilt': 1.0}
TERMS = list(W0)

d = json.load(open(A))
raw = []
for o in d:
    t = o['terms']
    raw.append({k: (t[k] / W0[k] if W0[k] else 0.0) for k in TERMS})
names = [o['ckpt'] for o in d]; scen = [o['scenario'] for o in d]

STEP_IDX = [i for i in range(len(d)) if scen[i] == 'шаг' and '3e' not in names[i]]
STEP_ALL = [i for i in range(len(d)) if scen[i] == 'шаг']
STAND = [i for i in range(len(d)) if scen[i] == 'стояние']
MARCH = [i for i in range(len(d)) if scen[i] == 'марш']
SWAY = [i for i in range(len(d)) if scen[i] == 'качание']


def tot(w, i):
    return sum(w[k] * raw[i][k] for k in TERMS)


# --- поиск: grid по ключевым весам; lock=0 (или 0.1), vel>=1, gait>=1, lift>=1.5, com<=.5, prog>=.4
best = None
for alive, up, vel, gait, lift, com, lock, prog in itertools.product(
        [0.3, 0.5], [0.15, 0.3], [1.0, 1.5, 2.0], [1.0, 2.0], [1.5, 3.0], [0.0, 0.15, 0.25, 0.5], [0.0, 0.1, 0.6], [0.4, 1.0]):
    w = dict(W0); w.update({'alive': alive, 'r_up': up, 'r_vel': vel, 'r_gait': gait, 'r_lift': lift,
                            'r_com': com, 'r_lock': lock, 'r_root_prog': prog})
    t = [tot(w, i) for i in range(len(d))]
    st = max(t[i] for i in STAND); mr = max(t[i] for i in MARCH); sw = max(t[i] for i in SWAY)
    sp = min(t[i] for i in STEP_IDX)
    if not (sp > st and sp > mr and sp > sw):
        continue
    gap = sp - max(st, mr, sw)
    dev = abs(alive - .5) + abs(up - .3) + abs(vel - 1.0) + abs(gait - 1.0) + abs(lift - 1.5) + abs(com - .5) + abs(lock - .6) + abs(prog - .4)
    score = gap - 0.15 * dev
    if best is None or score > best[0]:
        best = (score, w, t, gap, dev)

if best is None:
    print('NO FEASIBLE WEIGHTS'); raise SystemExit(1)
score, w, t, gap, dev = best
print('BEST weights:', {k: w[k] for k in ('alive', 'r_up', 'r_vel', 'r_gait', 'r_lift', 'r_com', 'r_lock', 'r_root_prog')})
print('gap %.3f dev %.2f' % (gap, dev))
for i in range(len(d)):
    print('  %-34s %-8s %+.3f' % (names[i], scen[i], t[i]))
print('stand max %.3f march max %.3f sway max %.3f step min %.3f' % (
    max(t[i] for i in STAND), max(t[i] for i in MARCH), max(t[i] for i in SWAY), min(t[i] for i in STEP_IDX)))
json.dump({'weights': w, 'totals': {names[i]: float(t[i]) for i in range(len(d))},
           'verdict': 'PASS: step > stand/march/sway'},
          open(os.path.join(BC, 'reward_v2_arith_reweight.json'), 'w'), indent=1)
