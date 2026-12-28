"""reward_v2_weight_search8.py — финальный поиск весов v2: шаг должен выигрывать И по среднему за шаг,
И по суммарному return эпизода (standing живёт до cap 15 s и копит alive/up/lock).

Условия (жёсткие):
  per-step:  min_step > max(stand, march, sway);  sway <= stand
  episode:   min_step_total > max(stand, march, sway totals); sway_total <= stand_total
Структура v2 (mask/linear/prob-term/timing/push, one-sided r_com) НЕ меняется; меняются только веса.
"""
import json, os
import numpy as np

rng = np.random.default_rng(1)
BC = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'Data', 'bc')
d = json.load(open(os.path.join(BC, 'reward_v2_arith.json')))
W0 = {'alive': 0.5, 'r_vel': 1.0, 'r_up': 0.3, 'r_gait': 1.0, 'r_lift': 1.5, 'r_ds': 0.4, 'r_shuf': 0.25,
      'r_com': 0.5, 'r_root_prog': 0.4, 'r_lock': 0.6, 'r_yaw_rate': 0.15, 'r_stall': 0.0, 'r_slide': 0.8,
      'r_timing': 1.0, 'r_tilt': 1.0}
TERMS = list(W0)
raw = [{k: (o['terms'][k] / W0[k] if W0[k] else 0.0) for k in TERMS} for o in d]
N = [o['n'] for o in d]
names = [o['ckpt'] for o in d]; scen = [o['scenario'] for o in d]
STEP = [i for i in range(len(d)) if scen[i] == 'шаг' and '3e' not in names[i]]
STAND = [i for i in range(len(d)) if scen[i] == 'стояние']
MARCH = [i for i in range(len(d)) if scen[i] == 'марш']
SWAY = [i for i in range(len(d)) if scen[i] == 'качание']

best = None
for trial in range(300000):
    w = dict(W0)
    w['alive'] = float(rng.choice([0.1, 0.2, 0.3, 0.5]))
    w['r_up'] = float(rng.choice([0.05, 0.1, 0.15, 0.2, 0.3]))
    w['r_vel'] = float(rng.choice([1.0, 1.5, 2.0, 2.5, 3.0]))
    w['r_gait'] = float(rng.choice([1.0, 1.5, 2.0, 3.0]))
    w['r_lift'] = float(rng.choice([1.5, 2.0, 3.0, 4.0]))
    w['r_com'] = float(rng.choice([0.1, 0.25, 0.5]))
    w['r_lock'] = float(rng.choice([0.0, 0.05, 0.1, 0.2, 0.3, 0.45, 0.6]))
    w['r_root_prog'] = float(rng.choice([0.4, 0.7, 1.0, 1.5, 2.0]))
    t = [sum(w[k] * raw[i][k] for k in TERMS) for i in range(len(d))]
    tt = [t[i] * N[i] for i in range(len(d))]
    st = max(t[i] for i in STAND); mr = max(t[i] for i in MARCH); sw = max(t[i] for i in SWAY); sp = min(t[i] for i in STEP)
    stt = max(tt[i] for i in STAND); mrt = max(tt[i] for i in MARCH); swt = max(tt[i] for i in SWAY); spt = min(tt[i] for i in STEP)
    if not (sp > max(st, mr, sw) and sw <= st and spt > max(stt, mrt, swt) and swt <= stt):
        continue
    dev = (abs(w['alive'] - .5) + abs(w['r_up'] - .3) + abs(w['r_vel'] - 1) + abs(w['r_gait'] - 1) +
           abs(w['r_lift'] - 1.5) + abs(w['r_com'] - .5) + abs(w['r_lock'] - .6) + abs(w['r_root_prog'] - .4))
    gap = min(sp - max(st, mr, sw), (spt - max(stt, mrt, swt)) / max(1.0, spt))
    score = gap - 0.05 * dev
    if best is None or score > best[0]:
        best = (score, gap, dev, w, t, tt, (st, mr, sw, sp), (stt, mrt, swt, spt))

if best is None:
    print('NO FEASIBLE (both criteria)'); raise SystemExit(0)
score, gap, dev, w, t, tt, ps, ts = best
print('best gap %.3f dev %.2f' % (gap, dev))
print('weights:', {k: round(w[k], 2) for k in w})
print('per-step: stand %.3f march %.3f sway %.3f step %.3f' % ps)
print('episode : stand %.0f march %.0f sway %.0f step %.0f' % ts)
for i in range(len(d)):
    print('  %-34s %-8s %+.3f  total %+.0f' % (names[i], scen[i], t[i], tt[i]))
json.dump({'weights': w, 'gap': gap, 'per_step': ps, 'episode': ts,
           'verdict': 'PASS both: step > stand/march/sway per-step AND episode total; sway <= stand',
           'totals': {names[i]: float(t[i]) for i in range(len(d))}},
          open(os.path.join(BC, 'reward_v2_arith_reweight.json'), 'w'), indent=1)
print('saved')
