"""reward_v2_weight_search.py — пересчёт весов reward v2 после СТОП-арифметики.

Сырые средние по термам (per-frame) из reward_v2_arith.json (веса там были v2-дефолтные).
Ищем веса (alive, up, lock, vel, com, ...) такие, что:
  standing < step (все кандидаты «шага»), march < step, sway <= standing.
Минимально отходим от приказных дефолтов.
"""
import json, os, itertools
import numpy as np

BC = os.path.dirname(os.path.abspath(__file__))
A = os.path.join(os.path.dirname(BC), 'Data', 'bc', 'reward_v2_arith.json')
W0 = {'alive': 0.5, 'r_vel': 1.0, 'r_up': 0.3, 'r_gait': 1.0, 'r_lift': 1.5, 'r_ds': 0.4, 'r_shuf': 0.25,
      'r_com': 0.5, 'r_root_prog': 0.4, 'r_lock': 0.6, 'r_yaw_rate': 0.15, 'r_stall': 0.0, 'r_slide': 0.8,
      'r_timing': 1.0, 'r_tilt': 1.0}
TERMS = list(W0)

d = json.load(open(A))
raw = []
for o in d:
    t = o['terms']
    raw.append({k: (t[k] / W0[k] if W0[k] else 0.0) for k in TERMS})
names = [o['ckpt'] for o in d]
scen = [o['scenario'] for o in d]


def tot(w, i):
    return sum(w[k] * raw[i][k] for k in TERMS)


def report(w, verbose=True):
    t = [tot(w, i) for i in range(len(d))]
    if verbose:
        for i in range(len(d)):
            print('  %-34s %-8s %+.3f' % (names[i], scen[i], t[i]))
    return t


if __name__ == '__main__':
    print('=== baseline (приказные веса) ===')
    t = report(W0)
    stand_idx = [i for i, s in enumerate(scen) if s == 'стояние']
    march_idx = [i for i, s in enumerate(scen) if s == 'марш']
    sway_idx = [i for i, s in enumerate(scen) if s == 'качание']
    step_idx = [i for i, s in enumerate(scen) if s == 'шаг']
    print('standing mean %.3f march mean %.3f sway mean %.3f step mean %.3f' % (
        np.mean([t[i] for i in stand_idx]), np.mean([t[i] for i in march_idx]), np.mean([t[i] for i in sway_idx]), np.mean([t[i] for i in step_idx])))
    print('VERDICT:', 'PASS' if np.mean([t[i] for i in stand_idx]) < np.mean([t[i] for i in step_idx]) and np.mean([t[i] for i in march_idx]) < np.mean([t[i] for i in step_idx]) else 'STOP')

    # ---- поиск весов
    best = None
    for alive, up, lock, vel, com in itertools.product([0.25, 0.3, 0.4, 0.5], [0.15, 0.2, 0.3], [0.1, 0.2, 0.3, 0.6],
                                                        [1.0, 1.5, 2.0], [0.25, 0.5]):
        w = dict(W0); w.update({'alive': alive, 'r_up': up, 'r_lock': lock, 'r_vel': vel, 'r_com': com})
        t = [tot(w, i) for i in range(len(d))]
        st = np.mean([t[i] for i in stand_idx]); mr = np.mean([t[i] for i in march_idx]); sw = np.mean([t[i] for i in sway_idx]); sp = min(t[i] for i in step_idx)
        if not (st < sp and mr < sp): continue
        # margin зазора
        gap = sp - max(st, mr)
        # небольшое отклонение от дефолта
        dev = abs(alive - .5) + abs(up - .3) + abs(lock - .6) + abs(vel - 1.0) + abs(com - .5)
        score = gap - 0.3 * dev
        if best is None or score > best[0]:
            best = (score, w, t)
    if best:
        print('\n=== best re-weighted ===')
        w = best[1]; print(w)
        report(w)
        print('gap %.3f' % (min(tot(w, i) for i in step_idx) - max(np.mean([tot(w, i) for i in stand_idx]), np.mean([tot(w, i) for i in march_idx]))))
        json.dump(w, open(os.path.join(os.path.dirname(BC), 'Data', 'bc', 'reward_v2_weights_recal.py.json'), 'w'), indent=1)
        json.dump({'weights': w, 'totals': {names[i]: float(tot(w, i)) for i in range(len(d))}},
                  open(os.path.join(os.path.dirname(BC), 'Data', 'bc', 'reward_v2_arith_reweight.json'), 'w'), indent=1)
    else:
        print('no feasible weights in grid')
