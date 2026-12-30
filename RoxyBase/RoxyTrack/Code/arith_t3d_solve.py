"""arith_t3d_solve.py — подбор весов T3d (w_alive=0) так, чтобы ходьба stage2e была выше ЛЮБОЙ
capture-политики и по per-step, и по дисконтированному return (γ=.99)."""
import json, os, itertools
import numpy as np

BC = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'Data', 'bc')
S = json.load(open(os.path.join(BC, 'arith_t3d_seqs.json')))
POLS = list(S)
WALK = 'ppo_vel_shape_2e_ck200k.pt'
OTH = [p for p in POLS if p != WALK]


def rs_of(seq, w):
    out = []
    for d in seq:
        out.append(w['step'] * d['r_step'] + w['xi'] * d['r_xi'] + w['vel'] * d['r_vel']
                   + w['slide'] * d['r_slide'] + w['ds'] * d['ds'] + w['lean'] * d['lean']
                   + w['tilt'] * d['tilt'] + w['alt'] * d['alt'])
    return np.array(out)


def metric(seq, w):
    rs = rs_of(seq, w)
    g = 0.99
    return float(rs.mean()), float(np.sum(rs * g ** np.arange(len(rs))))


res = []
for step, xi, vel, alt, tilt, lean, ds in itertools.product(
        [1.0, 1.5, 2.0, 3.0], [0.2, 0.3, 0.5], [0.5, 1.0, 1.5, 2.0], [0.25, 0.5, 1.0],
        [0.2, 0.3, 0.5, 0.8], [0.25, 0.5, 1.0], [0.1, 0.25, 0.5]):
    w = dict(step=step, xi=xi, vel=vel, alt=alt, tilt=-tilt, lean=-lean, ds=-ds, slide=0.8)
    wm, wd = metric(S[WALK], w)
    ok = True; best_rps = -9; best_disc = -9
    for p in OTH:
        m, d = metric(S[p], w)
        if m >= wm or d >= wd:
            ok = False; break
        best_rps = max(best_rps, m); best_disc = max(best_disc, d)
    if ok:
        res.append((min(wm - best_rps, (wd - best_disc) / max(1.0, abs(wd))), w, wm, wd, best_rps, best_disc))
res.sort(key=lambda x: -x[0])
print('feasible (per-step AND discounted):', len(res))
for gap, w, wm, wd, br, bd in res[:10]:
    print('gap %.4f | step %.1f xi %.1f vel %.1f alt %.1f tilt %.1f lean %.1f ds %.2f | walk rps %.4f disc %.3f | worst other rps %.4f disc %.3f' % (
        gap, w['step'], w['xi'], w['vel'], w['alt'], -w['tilt'], -w['lean'], -w['ds'], wm, wd, br, bd))
if res:
    gap, w, wm, wd, br, bd = res[0]
    json.dump(dict(weights=w, walk_rps=wm, walk_disc=wd, worst_rps=br, worst_disc=bd,
                   note='w_alive=0, xi_single=1, vel_single=1, alive_both_mult=.5, tilt_both_w=weight'),
              open(os.path.join(BC, 'arith_t3d_chosen.json'), 'w'), indent=1)
    print('saved')
