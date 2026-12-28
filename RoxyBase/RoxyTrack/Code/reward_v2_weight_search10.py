"""reward_v2_weight_search10.py — точная настройка вокруг выбранных весов: добить sway <= stand
(сейчас distill-idle 1.140 > zero-stand 1.135 на 0.4%). Варьируем W_VEL, W_UP, W_TILT, W_LOCK."""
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

BASE = {'alive': 0.5, 'r_vel': 2.0, 'r_up': 0.1, 'r_gait': 3.0, 'r_lift': 4.0, 'r_ds': 0.4, 'r_shuf': 0.25,
        'r_com': 0.5, 'r_root_prog': 1.5, 'r_lock': 0.6, 'r_yaw_rate': 0.15, 'r_stall': 0.0, 'r_slide': 0.8,
        'r_timing': 1.0, 'r_tilt': 1.0}


def tot(w, i):
    return sum(w[k] * raw[i][k] for k in TERMS)


res = []
for vel, up, lock, tilt in itertools.product([1.0, 1.25, 1.5, 1.75, 2.0], [0.05, 0.1, 0.15], [0.3, 0.45, 0.6],
                                              [1.0, 1.5, 2.0, 3.0]):
    w = dict(BASE); w.update({'r_vel': vel, 'r_up': up, 'r_lock': lock, 'r_tilt': tilt})
    t = [tot(w, i) for i in range(len(d))]
    st = max(t[i] for i in STAND); mr = max(t[i] for i in MARCH); sw = max(t[i] for i in SWAY); sp = min(t[i] for i in STEP)
    res.append((sw <= st and sp > max(st, mr, sw), sp - max(st, mr, sw), w, st, mr, sw, sp))
ok = [r for r in res if r[0]]
ok.sort(key=lambda x: -x[1])
print('strict PASS configs:', len(ok))
for _, gap, w, st, mr, sw, sp in ok[:10]:
    print('gap %.3f | vel %.2f up %.2f lock %.2f tilt %.2f | stand %.3f march %.3f sway %.3f step %.3f' % (
        gap, w['r_vel'], w['r_up'], w['r_lock'], w['r_tilt'], st, mr, sw, sp))
if ok:
    _, gap, w, st, mr, sw, sp = ok[0]
    json.dump({'weights': w, 'gap': gap, 'per_step': [st, mr, sw, sp],
               'verdict': 'PASS strict: min(step) > max(stand,march,sway), sway <= stand',
               'totals': {names[i]: float(tot(w, i)) for i in range(len(d))}},
              open(os.path.join(BC, 'reward_v2_arith_reweight.json'), 'w'), indent=1)
    print('saved')
