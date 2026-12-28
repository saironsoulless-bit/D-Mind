"""diag_v2_term_cause.py — что обрывает эпизоды v2: h<.6, tilt>40&marg<-.2, или p=.3 при tilt>20."""
import sys, os, json
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import numpy as np, torch
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
from track_env import RoxyTrackEnv
from eval_vel import load_pol
import ppo_vel_shape_v2 as P

BC = os.path.join(os.path.dirname(HERE), 'Data', 'bc')
CLIP = os.path.join(BC, 'stand_work_clip_15s.npz')
ROWS = [{'clip_id': 'stand', 'npz': CLIP, 'dataset': 'SOMA'}]


def main(ck='ppo_vel_shape_v2.pt', n_ep=30):
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    pol, _ = load_pol(os.path.join(BC, ck))
    P.PUSH_ON = False
    cause = {}; rows = []
    for e in range(n_ep):
        roll = P.ShapedRoll(env, ROWS, np.random.default_rng(7000 + e)); ob = roll.reset(ROWS)
        n = 0; why = 'cap'
        for k in range(P.EP_CAP):
            with torch.no_grad():
                a = pol(torch.as_tensor(ob[None], dtype=torch.float32)).numpy()[0]
            ob, rew, term, trunc, info = roll.step(a); n += 1
            if term:
                if info['h'] < 0.6: why = 'h<0.6'
                elif float(info['tilt']) > 40 and np.isfinite(info['cmargin']) and info['cmargin'] < -0.2: why = 'tilt>40&marg<-.2'
                elif float(info['tilt']) > 20: why = 'tilt>20 p=.3'
                else: why = 'other'
                break
            if trunc: why = 'trunc'; break
        cause[why] = cause.get(why, 0) + 1
        rows.append(dict(ep=e, n=n, why=why, tilt=round(float(info['tilt']), 1), h=round(float(info['h']), 3),
                         cmargin=round(float(info['cmargin']) if np.isfinite(info['cmargin']) else 0, 3)))
    print(json.dumps(cause)); print('mean n', np.mean([r['n'] for r in rows]))
    for r in rows[:12]: print(r)
    json.dump({'cause': cause, 'rows': rows}, open(os.path.join(BC, 'diag_v2_term_cause.json'), 'w'), indent=1)


if __name__ == '__main__':
    main()
