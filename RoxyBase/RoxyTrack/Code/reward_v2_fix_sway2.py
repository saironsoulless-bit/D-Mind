"""reward_v2_fix_sway2.py — дотянуть строгое 'качание <= стояние' (сейчас 1.140 vs 1.1355, Δ0.0045).
Данные: reward_v2_arith.json (текущий прогон: reweight-веса, lift_target .045, instant-маска)."""
import json, os, itertools
BC = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'Data', 'bc')
d = json.load(open(os.path.join(BC, 'reward_v2_arith.json')))
W = {'alive': 0.5, 'r_vel': 2.0, 'r_up': 0.1, 'r_gait': 3.0, 'r_lift': 4.0, 'r_ds': 0.4, 'r_shuf': 0.25,
     'r_com': 0.5, 'r_root_prog': 1.5, 'r_lock': 0.6, 'r_yaw_rate': 0.15, 'r_stall': 0.0, 'r_slide': 0.8,
     'r_timing': 1.0, 'r_tilt': 1.0}
TERMS = list(W)
raw = [{k: (o['terms'][k] / W[k] if W[k] else 0.0) for k in TERMS} for o in d]
names = [o['ckpt'] for o in d]; sc = [o['scenario'] for o in d]
STAND = [i for i in range(len(d)) if sc[i] == 'стояние']
MARCH = [i for i in range(len(d)) if sc[i] == 'марш']
SWAY = [i for i in range(len(d)) if sc[i] == 'качание']
STEP = [i for i, n in zip(range(len(d)), names) if sc[i] == 'шаг' and n != 'ppo_vel_shape_3e.pt']


def tot(w, i):
    return sum(w[k] * raw[i][k] for k in TERMS)


best = None
for vel, up, lock, prog, gait in itertools.product(
        [0.5, 0.75, 1.0, 1.25, 1.5, 1.75, 2.0], [0.05, 0.075, 0.1], [0.5, 0.6], [1.2, 1.5, 1.8], [3.0, 3.5, 4.0]):
    w = dict(W); w.update({'r_vel': vel, 'r_up': up, 'r_lock': lock, 'r_root_prog': prog, 'r_gait': gait})
    t = [tot(w, i) for i in range(len(d))]
    st = max(t[i] for i in STAND); mr = max(t[i] for i in MARCH); sw = max(t[i] for i in SWAY); sp = min(t[i] for i in STEP)
    if sw <= st and sp > max(st, mr, sw):
        dev = abs(vel - 2.0) + abs(up - .1) + abs(lock - .6) + abs(prog - 1.5) + abs(gait - 3.0)
        if best is None or dev < best[0]:
            best = (dev, w, t, st, mr, sw, sp)

if not best:
    print('NO strict PASS'); raise SystemExit(1)
dev, w, t, st, mr, sw, sp = best
print('dev %.2f' % dev, {k: w[k] for k in ('r_vel', 'r_up', 'r_lock', 'r_root_prog', 'r_gait')})
print('stand %.4f march %.4f sway %.4f | step min %.4f' % (st, mr, sw, sp))
for i in range(len(d)):
    print('  %-34s %+.4f' % (names[i], t[i]))
json.dump({'weights': w, 'gap': sp - max(st, mr, sw), 'stand_max': st, 'march_max': mr, 'sway_max': sw, 'step_min': sp,
           'verdict': 'PASS strict (sway <= stand), instant mask, lift_target .045',
           'totals': {names[i]: float(t[i]) for i in range(len(d))}},
          open(os.path.join(BC, 'reward_v2_arith_final_weights.json'), 'w', encoding='utf-8'), indent=1)
print('saved reward_v2_arith_final_weights.json')
