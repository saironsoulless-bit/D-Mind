"""g1gain_canon.py — канонический eval gate/distill на новом gain (порог 5°) через eval_ramp/eval_idle.

Запуск: python g1gain_canon.py gate_policy.pt distill_policy.pt [--n_ep 10]
Перед импортом eval_ramp патчит roxy_model.POS_XML → g1gain XML, поэтому RoxyTrackEnv() внутри создаётся с новым gain.
"""
import sys, os, json, argparse
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import roxy_model
G1GAIN = os.path.join(HERE, 'roxy_track_v3_g1gain.xml')
if '--orig' not in sys.argv:
    roxy_model.POS_XML = G1GAIN
from track_env import RoxyTrackEnv
from eval_ramp import load_policy, eval_set, eval_stand_work
BC = os.path.join(os.path.dirname(HERE), 'Data', 'bc')

if __name__ == '__main__':
    ap = argparse.ArgumentParser()
    ap.add_argument('ckpt', nargs='+')
    ap.add_argument('--n_ep', type=int, default=10)
    ap.add_argument('--out', default='')
    ap.add_argument('--tag', default='g1gain')
    ap.add_argument('--orig', action='store_true')
    a = ap.parse_args()
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    print('XML:', roxy_model.POS_XML, '| hip gain %.0f (sat %.1f deg)' % (
        env.m.actuator_gainprm[32, 0], env.m.actuator_forcerange[32, 1] / env.m.actuator_gainprm[32, 0] * 57.2958), flush=True)
    cands = json.load(open(os.path.join(BC, 'stable_candidates_v2.json'), encoding='utf-8'))['selected_clips']
    res = {}
    for cp in a.ckpt:
        pol, ck = load_policy(cp)
        ev = eval_set(env, pol, cands, n_ep=a.n_ep)
        st = eval_stand_work(env, pol, n_ep=a.n_ep)
        s = ev['summary']
        res[os.path.basename(cp)] = {'walk': ev, 'stand': st}
        print('== %s [%s]' % (os.path.basename(cp), a.tag))
        print('  WALKING %.3f guard %.3f gait %.3f surv %.2f±%.2f MPJPE %.3f flight %.3f frozen %d' % (
            s['walking_survival'], s['walking_survival_guard'], s.get('gait_cycle_frac', -1), s['surv_mean'], s['surv_std'],
            s['mpjpe_mean'], s['flight_mean'], s['frozen_episodes']), flush=True)
        print('  STAND_work %.2f±%.2f frac>=4 %.2f dev %.5f' % (st['surv_mean'], st['surv_std'], st['frac_ge_4s'], st['dev_sq']), flush=True)
    if a.out:
        json.dump(res, open(a.out, 'w'), indent=1); print('saved', a.out)
