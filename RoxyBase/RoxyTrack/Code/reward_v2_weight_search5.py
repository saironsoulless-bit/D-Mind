"""reward_v2_weight_search5.py — расширенный случайный поиск весов v2 после СТОП-арифметики.

Требуем: step_min > max(stand, march, sway); ищем максимальный запас при минимальных правках от приказа.
Варьируем: W_ALIVE, W_UP, W_VEL, W_GAIT, W_LIFT, W_COM, W_LOCK, W_PROG, W_YAW_RATE, W_SLIDE, W_SHUF, W_DS.
"""
import json, os
import numpy as np

rng = np.random.default_rng(0)
BC = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'Data', 'bc')
d = json.load(open(os.path.join(BC, 'reward_v2_arith.json')))
W0 = {'alive': 0.5, 'r_vel': 1.0, 'r_up': 0.3, 'r_gait': 1.0, 'r_lift': 1.5, 'r_ds': 0.4, 'r_shuf': 0.25,
      'r_com': 0.5, 'r_root_prog': 0.4, 'r_lock': 0.6, 'r_yaw_rate': 0.15, 'r_stall': 0.0, 'r_slide': 0.8,
      'r_timing': 1.0, 'r_tilt': 1.0}
TERMS = list(W0)
raw = [{k: (o['terms'][k] / W0[k] if W0[k] else 0.0) for k in TERMS} for o in d]
names = [o['ckpt'] for o in d]; scen = [o['scenario'] for o in d]
STEP = [i for i in range(len(d)) if scen[i] == 'шаг' and '3e' not in names[i]]
STAND = [i for i in range(len(d)) if scen[i] == 'стояние']
MARCH = [i for i in range(len(d)) if scen[i] == 'марш']
SWAY = [i for i in range(len(d)) if scen[i] == 'качание']


def totals(w):
    return [sum(w[k] * raw[i][k] for k in TERMS) for i in range(len(d))]


best = []
for trial in range(200000):
    w = dict(W0)
    w['alive'] = float(rng.choice([0.2, 0.3, 0.5]))
    w['r_up'] = float(rng.choice([0.1, 0.15, 0.2, 0.3]))
    w['r_vel'] = float(rng.choice([1.0, 1.25, 1.5, 2.0]))
    w['r_gait'] = float(rng.choice([1.0, 1.5, 2.0]))
    w['r_lift'] = float(rng.choice([1.5, 2.0, 2.5, 3.0]))
    w['r_com'] = float(rng.choice([0.0, 0.1, 0.25, 0.5]))
    w['r_lock'] = float(rng.choice([0.0, 0.1, 0.2, 0.3, 0.45, 0.6]))
    w['r_root_prog'] = float(rng.choice([0.4, 0.7, 1.0, 1.5]))
    t = totals(w)
    st = max(t[i] for i in STAND); mr = max(t[i] for i in MARCH); sw = max(t[i] for i in SWAY)
    sp = min(t[i] for i in STEP)
    gap = sp - max(st, mr, sw)
    if gap > 0:
        dev = (abs(w['alive'] - .5) + abs(w['r_up'] - .3) + abs(w['r_vel'] - 1) + abs(w['r_gait'] - 1) +
               abs(w['r_lift'] - 1.5) + abs(w['r_com'] - .5) + abs(w['r_lock'] - .6) + abs(w['r_root_prog'] - .4))
        best.append((gap, dev, w, st, mr, sw, sp))
best.sort(key=lambda x: (-x[0], x[1]))
print('feasible', len(best))
seen = set()
for gap, dev, w, st, mr, sw, sp in best[:60]:
    key = tuple(round(w[k], 2) for k in ('alive', 'r_up', 'r_vel', 'r_gait', 'r_lift', 'r_com', 'r_lock', 'r_root_prog'))
    if key in seen: continue
    seen.add(key)
    print('gap %.3f dev %.2f | alive %.2f up %.2f vel %.2f gait %.2f lift %.2f com %.2f lock %.2f prog %.2f | stand %.3f march %.3f sway %.3f step %.3f' % (
        gap, dev, w['alive'], w['r_up'], w['r_vel'], w['r_gait'], w['r_lift'], w['r_com'], w['r_lock'], w['r_root_prog'],
        st, mr, sw, sp))
    if len(seen) >= 12: break
if best:
    gap, dev, w, st, mr, sw, sp = best[0]
    json.dump({'weights': w, 'gap': gap, 'verdict': 'PASS',
               'totals': {names[i]: float(totals(w)[i]) for i in range(len(d))}},
              open(os.path.join(BC, 'reward_v2_arith_reweight.json'), 'w'), indent=1)
    print('saved:', {k: w[k] for k in w})
