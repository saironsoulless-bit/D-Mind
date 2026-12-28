"""reward_v2_weight_search4.py — расширенный поиск весов v2 (one-sided com .5 фиксирован).
Ищем зазор step_min − max(stand, march, sway) максимальный при разумном отклонении от дефолтов."""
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


def tot(w, i):
    return sum(w[k] * raw[i][k] for k in TERMS)


res = []
for vel, gait, lift, lock, prog in itertools.product(
        [1.0, 1.25, 1.5, 2.0], [1.0, 1.5, 2.0], [1.5, 2.0, 2.5, 3.0], [0.0, 0.1, 0.2, 0.3, 0.6], [0.0, 0.2, 0.4, 0.7, 1.0]):
    w = dict(W0); w.update({'r_vel': vel, 'r_gait': gait, 'r_lift': lift, 'r_lock': lock, 'r_root_prog': prog})
    t = [tot(w, i) for i in range(len(d))]
    st = max(t[i] for i in STAND); mr = max(t[i] for i in MARCH); sw = max(t[i] for i in SWAY)
    sp = min(t[i] for i in STEP)
    gap = sp - max(st, mr, sw)
    if gap > 0:
        res.append((gap, w, st, mr, sw, sp))
res.sort(key=lambda x: -x[0])
print('feasible', len(res), 'best gap %.3f' % res[0][0] if res else '')
for gap, w, st, mr, sw, sp in res[:10]:
    print('gap %.3f | vel %.2f gait %.2f lift %.2f lock %.2f prog %.2f | stand %.3f march %.3f sway %.3f step %.3f' % (
        gap, w['r_vel'], w['r_gait'], w['r_lift'], w['r_lock'], w['r_root_prog'], st, mr, sw, sp))
if res:
    gap, w, st, mr, sw, sp = res[0]
    json.dump({'weights': w, 'gap': gap, 'verdict': 'PASS',
               'totals': {names[i]: float(tot(w, i)) for i in range(len(d))}},
              open(os.path.join(BC, 'reward_v2_arith_reweight.json'), 'w'), indent=1)
    print('saved reward_v2_arith_reweight.json')
