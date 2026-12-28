"""reward_v2_fix_sway.py — добить строгое 'качание <= стояние' лёгкой правкой W_VEL (и, если надо, W_UP/W_PROG).
Сырые термы — из reward_v2_arith_reweight.json (прогон с lift_target .045, 450 шагов, без толчков).
Классификация: шаг = 2e ck200k, 3p, 3d ck301k; 3e (v=-.058, вращение/скольжение) — НЕ шаг.
"""
import json, os, itertools
import numpy as np

BC = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'Data', 'bc')
A = json.load(open(os.path.join(BC, 'reward_v2_arith_reweight.json')))
RE = A['weights']; res = A['results']
TERMS = ['alive', 'r_vel', 'r_up', 'r_gait', 'r_lift', 'r_ds', 'r_shuf', 'r_com', 'r_root_prog', 'r_lock',
         'r_yaw_rate', 'r_stall', 'r_slide', 'r_timing', 'r_tilt']
raw = [{k: (o['terms'][k] / RE[k] if RE[k] else 0.0) for k in TERMS} for o in res]
names = [o['ckpt'] for o in res]; scen = [o['scenario'] for o in res]

STAND = [i for i in range(len(res)) if scen[i] == 'стояние']
MARCH = [i for i in range(len(res)) if scen[i] == 'марш']
SWAY = [i for i in range(len(res)) if scen[i] == 'качание']
STEP = [i for i, n in zip(range(len(res)), names) if scen[i] == 'шаг' and n != 'ppo_vel_shape_3e.pt']


def tot(w, i):
    return sum(w[k] * raw[i][k] for k in TERMS)


best = None
for vel, up, prog, lock in itertools.product(
        [0.3, 0.5, 0.75, 1.0, 1.25, 1.5, 2.0], [0.05, 0.1, 0.15], [1.0, 1.5], [0.45, 0.6]):
    w = dict(RE); w.update({'r_vel': vel, 'r_up': up, 'r_root_prog': prog, 'r_lock': lock})
    t = [tot(w, i) for i in range(len(res))]
    st = max(t[i] for i in STAND); mr = max(t[i] for i in MARCH); sw = max(t[i] for i in SWAY); sp = min(t[i] for i in STEP)
    if sw <= st and sp > max(st, mr, sw):
        dev = abs(vel - 2.0) + abs(up - 0.1) + abs(prog - 1.5) + abs(lock - 0.6)
        if best is None or dev < best[0]:
            best = (dev, w, t, st, mr, sw, sp)

if best is None:
    print('NO strict PASS'); raise SystemExit(1)
dev, w, t, st, mr, sw, sp = best
print('STRICT PASS, dev %.2f' % dev, {k: w[k] for k in ('r_vel', 'r_up', 'r_root_prog', 'r_lock')})
print('per-step: stand max %.3f march max %.3f sway max %.3f step min %.3f' % (st, mr, sw, sp))
for i in range(len(res)):
    print('  %-34s %-8s %+.3f' % (names[i], scen[i], t[i]))
json.dump({'weights': w, 'gap': sp - max(st, mr, sw),
           'verdict': 'PASS strict: min(step) > max(stand,march,sway); sway <= stand; one-sided com .5 kept',
           'totals': {names[i]: float(t[i]) for i in range(len(res))}},
          open(os.path.join(BC, 'reward_v2_arith_final_weights.json'), 'w', encoding='utf-8'), indent=1)
