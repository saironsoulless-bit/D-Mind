"""reward_v2_weight_search7.py — строгий поиск весов: min(step) > max(stand, march, sway) И sway <= stand.
one-sided r_com .5 фиксирован; структура v2 фиксирована."""
import json, os, itertools
import numpy as np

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


feas = []
for gait, lift, lock, up, vel, prog in itertools.product(
        [1.0, 1.5, 2.0, 2.5, 3.0, 4.0], [1.5, 2.0, 2.5, 3.0, 4.0], [0.0, 0.1, 0.2, 0.3, 0.45, 0.6],
        [0.05, 0.1, 0.2, 0.3], [1.0, 1.5, 2.0, 2.5], [0.4, 0.7, 1.0, 1.5, 2.0]):
    w = dict(W0); w.update({'r_gait': gait, 'r_lift': lift, 'r_lock': lock, 'r_up': up, 'r_vel': vel, 'r_root_prog': prog})
    t = totals(w)
    st = max(t[i] for i in STAND); mr = max(t[i] for i in MARCH); sw = max(t[i] for i in SWAY); sp = min(t[i] for i in STEP)
    if sw <= st and sp > max(st, mr, sw):
        feas.append((sp - max(st, mr, sw), w, st, mr, sw, sp))
feas.sort(key=lambda x: -x[0])
print('feasible strict:', len(feas))
for gap, w, st, mr, sw, sp in feas[:15]:
    print('gap %.3f | vel %.2f gait %.2f lift %.2f lock %.2f up %.2f prog %.2f | stand %.3f march %.3f sway %.3f step %.3f' % (
        gap, w['r_vel'], w['r_gait'], w['r_lift'], w['r_lock'], w['r_up'], w['r_root_prog'], st, mr, sw, sp))
if feas:
    gap, w, st, mr, sw, sp = feas[0]
    json.dump({'weights': w, 'gap': gap, 'verdict': 'PASS strict: min(step) > max(stand,march,sway), sway <= stand',
               'totals': {names[i]: float(totals(w)[i]) for i in range(len(d))}},
              open(os.path.join(BC, 'reward_v2_arith_reweight.json'), 'w'), indent=1)
    print('saved')
