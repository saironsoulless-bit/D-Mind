"""arith_t3c_solve.py — подбор весов T3c по сырым термам.

Допущения: xi_single=1, vel_single=1, alive_both_mult=.5 (как в патче).
Ищем (w_alive, w_step, w_xi, w_vel, w_ds, w_lean, w_tilt) с:
  walking stage2e > standing t3b final, walking > leaning t3b ck51k, и > t2.
"""
import json, os, itertools
import numpy as np

BC = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'Data', 'bc')
S = json.load(open(os.path.join(BC, 'arith_t3c_rawstats.json')))
# terms per policy (raw averages)
names = list(S)
T = {n: S[n] for n in names}
# NOTE: alive_both already includes mult .5; alive includes (both&v>.05)*mult. For generic reweight use:
# alive_eff = alive_both (already discounted) + (alive - alive_both)  -> we only have 'alive' discounted.
# Recompute from raw: acc['alive'] was accumulated WITH mult. So use it as the alive_eff.
def tot(w, n):
    t = T[n]
    return (w['alive'] * t['alive'] + w['step'] * t['r_step'] + w['xi'] * t['r_xi'] + w['vel'] * t['r_vel']
            - w['slide'] * t['r_slide'] * 0 + w['ds'] * t['r_ds'] + w['tilt'] * (t['tilt'] / 60.0)
            + w['lean'] * t['r_lean'] + w['alt'] * t['alt'])

res = []
for alive, step, xi, vel, ds, tilt, lean in itertools.product(
        [0.2, 0.3, 0.4, 0.5], [1.0, 1.5, 2.0], [0.1, 0.2, 0.3, 0.5], [0.25, 0.5, 0.75, 1.0, 1.5],
        [0.25, 0.4, 0.6, 0.8], [0.2, 0.3, 0.4, 0.5], [0.2, 0.5, 1.0, 2.0]):
    w = dict(alive=alive, step=step, xi=xi, vel=vel, ds=-ds, tilt=-tilt, lean=-lean, slide=0.8, alt=0.5)
    st = tot(w, 'ppo_capture_t3b.pt'); le = tot(w, 'ppo_capture_t3b_ck51k.pt')
    wa = tot(w, 'ppo_vel_shape_2e_ck200k.pt'); t2 = tot(w, 'ppo_capture_t2.pt')
    if wa > st and wa > le and wa > t2:
        res.append((wa - max(st, le), w, st, le, wa, t2))
res.sort(key=lambda x: -x[0])
print('feasible', len(res))
for gap, w, st, le, wa, t2 in res[:10]:
    print('gap %.3f | alive %.2f step %.1f xi %.1f vel %.2f ds %.2f tilt %.1f lean %.1f | stand %.3f lean %.3f walk %.3f t2 %.3f' % (
        gap, w['alive'], w['step'], w['xi'], w['vel'], -w['ds'], -w['tilt'], -w['lean'], st, le, wa, t2))
if res:
    gap, w, st, le, wa, t2 = res[0]
    json.dump(dict(weights=w, gap=gap, stand=st, lean=le, walk=wa, t2=t2), open(os.path.join(BC, 'arith_t3c_chosen.json'), 'w'), indent=1)
