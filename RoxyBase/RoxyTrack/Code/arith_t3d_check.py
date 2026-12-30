"""arith_t3d_check.py — арифметика T3d (--w_alive 0) на всех политиках: per-step И дисконтированный return.

Политики: stage2e (ходит 3-4 шага), T3b final (стоит 8 с), T3c final (топтание 8 с),
T3c ck51k (3 шага + наклон), T3b ck51k и T2 (для полноты).
Сырые термы (все — средние на шаг) → взвешенная награда; затем per-step и Σ γ^t r.
"""
import sys, os, json, math
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import numpy as np, torch
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
from track_env import RoxyTrackEnv
from eval_ramp import load_policy
import ppo_capture_step as C

BC = C.BC
POLS = ['ppo_vel_shape_2e_ck200k.pt', 'ppo_capture_t3b.pt', 'ppo_capture_t3c.pt',
        'ppo_capture_t3c_ck51k.pt', 'ppo_capture_t3b_ck51k.pt', 'ppo_capture_t2.pt',
        'ppo_capture_t3.pt', 'ppo_capture_t3_ck151k.pt']


def seq(env, pol, steps=240):
    """пошаговые СЫРЫЕ компоненты (уже с учётом масок flags)."""
    roll = C.CaptureRoll(env, np.random.default_rng(123)); ob = roll.reset()
    out = []
    prev_alt = 0
    for k in range(steps):
        with torch.no_grad():
            a = pol(torch.as_tensor(ob[None], dtype=torch.float32)).numpy()[0]
        ob, r, term, trunc, info = roll.step(a)
        lc, rc = info['lc'], info['rc']; both = lc and rc
        v = float(env.d.qvel[2])
        d = dict(r_step=info['r_step'], r_xi=info['r_xi'], r_vel=info.get('r_vel', 0.0),
                 r_slide=info['r_slide'], tilt=float(info['tilt']) / 60.0,
                 dsalive=(1.0 if (both and v > 0.05) else 0.0),      # доля шага, где alive урезан
                 ds=(1.0 if (both and v > 0.1) else 0.0),
                 lean=(min(1.0, (float(info['tilt']) - 15.0) / 30.0)
                       if (both and v > 0.05 and float(info['tilt']) > 15.0) else 0.0),
                 alt=(info['alt'] - prev_alt), alive=info['alive'])
        prev_alt = info['alt']
        out.append(d)
        if term or trunc: break
    return out


def weighted(seq, w, alive_mult):
    """веса → массив наград на шаг."""
    rs = []
    for d in seq:
        aeff = d['alive'] * (alive_mult if d['dsalive'] else 1.0)
        r = (w['alive'] * aeff + w['step'] * d['r_step'] + w['xi'] * d['r_xi']
             + w['vel'] * d['r_vel'] + w['slide'] * d['r_slide'] + w['ds'] * d['ds']
             + w['lean'] * d['lean'] + w['tilt'] * d['tilt'] + w['alt'] * d['alt'])
        rs.append(r)
    return np.array(rs)


def stats(rs, gamma=0.99):
    return dict(rps=round(float(rs.mean()), 4), n=len(rs),
                disc=round(float(np.sum(rs * gamma ** np.arange(len(rs)))), 3))


if __name__ == '__main__':
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= .3; r.damper *= .3; r.vest_k *= .3
    # флаги T3d: xi_single 1, alive_both .5, tilt_both .5, vel_single 1, push_prob 0 (арифметика — без толчков)
    C.XI_SINGLE = 1; C.ALIVE_BOTH_MULT = 0.5; C.TILT_BOTH_W = 0.5; C.VEL_SINGLE = 1
    C.VAR_TILT = C.W_TILT; C.PUSH_PROB = 0.0
    # сырые термы не зависят от весов, КРОМЕ r_vel (масштаб W_VEL) и r_step (W_STEP) — берём сырые r_step/r_xi/r_vel
    C.W_VEL = 1.0; C.W_STEP = 1.0; C.W_XI = 1.0; C.W_ALT = 1.0; C.W_DS = 1.0; C.W_SLIDE = 1.0; C.W_TILT = 0.3
    seqs = {}
    for f in POLS:
        pol, _ = load_policy(os.path.join(BC, f))
        seqs[f] = seq(env, pol)
        print('%-30s n %3d alive %.2f  r_step %.3f r_xi %.3f r_vel %.3f alt %.3f tilt %.2f' % (
            f, len(seqs[f]), float(np.mean([d['alive'] for d in seqs[f]])),
            float(np.mean([d['r_step'] for d in seqs[f]])), float(np.mean([d['r_xi'] for d in seqs[f]])),
            float(np.mean([d['r_vel'] for d in seqs[f]])), float(np.mean([d['alt'] for d in seqs[f]])),
            float(np.mean([d['tilt'] for d in seqs[f]]))), flush=True)
    json.dump({k: v for k, v in seqs.items()}, open(os.path.join(BC, 'arith_t3d_seqs.json'), 'w'))

    # T3c weights but w_alive=0
    w = dict(alive=0.0, step=2.0, xi=0.5, vel=1.5, slide=0.8, ds=-0.25, lean=-0.5, tilt=-0.3, alt=0.5)
    print('\n== T3c weights, w_alive 0 ==')
    res = {}
    for f in POLS:
        rs = weighted(seqs[f], w, 0.5)
        res[f] = stats(rs)
        print('  %-30s %s' % (f, res[f]))
    json.dump(res, open(os.path.join(BC, 'arith_t3d_check.json'), 'w'), indent=1)
