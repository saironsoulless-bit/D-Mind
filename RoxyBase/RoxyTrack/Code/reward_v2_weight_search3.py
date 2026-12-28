"""reward_v2_weight_search3.py — топ-конфигурации пересчитанных весов v2 (минимальное отклонение)."""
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


feas = []
for alive, up, vel, gait, lift, com, lock, prog in itertools.product(
        [0.5], [0.3], [1.0, 1.25, 1.5, 1.75, 2.0], [1.0, 1.5], [1.5, 2.0, 2.5], [0.0, 0.1, 0.15, 0.25, 0.5], [0.3, 0.45, 0.6], [0.4, 0.6, 0.8, 1.0]):
    w = dict(W0); w.update({'alive': alive, 'r_up': up, 'r_vel': vel, 'r_gait': gait, 'r_lift': lift,
                            'r_com': com, 'r_lock': lock, 'r_root_prog': prog})
    t = [tot(w, i) for i in range(len(d))]
    st = max(t[i] for i in STAND); mr = max(t[i] for i in MARCH); sw = max(t[i] for i in SWAY)
    sp = min(t[i] for i in STEP)
    if not (sp > st and sp > mr and sp > sw):
        continue
    gap = sp - max(st, mr, sw)
    dev = (abs(vel - 1.0) + abs(gait - 1.0) + abs(lift - 1.5) + abs(com - .5) + abs(lock - .6) + abs(prog - .4)) / 6
    feas.append((dev, -gap, w, st, mr, sw, sp))
feas.sort(key=lambda x: (x[0], x[1]))
print('feasible', len(feas))
for dev, ng, w, st, mr, sw, sp in feas[:12]:
    print('dev %.3f gap %.3f | vel %.2f gait %.2f lift %.2f com %.2f lock %.2f prog %.2f | stand %.3f march %.3f sway %.3f step %.3f' % (
        dev, -ng, w['r_vel'], w['r_gait'], w['r_lift'], w['r_com'], w['r_lock'], w['r_root_prog'], st, mr, sw, sp))
if feas:
    dev, ng, w, st, mr, sw, sp = feas[0]
    print('CHOSEN:', {k: w[k] for k in w})
    json.dump({'weights': w}, open(os.path.join(BC, 'reward_v2_weights_chosen.json'), 'w'), indent=1)
