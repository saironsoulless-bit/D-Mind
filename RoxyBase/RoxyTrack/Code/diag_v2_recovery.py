"""diag_v2_recovery.py — детали recovery после толчков: сколько толчков, tilt до/после, выжил ли 2 с."""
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


def main(ck='ppo_vel_shape_v2.pt', n_ep=10):
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    pol, _ = load_pol(os.path.join(BC, ck))
    P.PUSH_ON = True
    out = []
    for e in range(n_ep):
        roll = P.ShapedRoll(env, ROWS, np.random.default_rng(7000 + e)); ob = roll.reset(ROWS)
        n = 0; tiltmax = 0.0; rec = False
        for k in range(P.EP_CAP):
            with torch.no_grad():
                a = pol(torch.as_tensor(ob[None], dtype=torch.float32)).numpy()[0]
            ob, rew, term, trunc, info = roll.step(a); n += 1
            tiltmax = max(tiltmax, float(info['tilt']))
            if term or trunc: break
        pl = roll.push_log
        out.append(dict(ep=e, n=n, surv=round(n / 30, 2), tiltmax=round(tiltmax, 1), n_push=len(pl),
                        pushes=pl[:6]))
    json.dump(out, open(os.path.join(BC, 'diag_v2_recovery.json'), 'w'), indent=1)
    for o in out:
        print('ep %d n %d surv %.2f tiltmax %.1f pushes %d' % (o['ep'], o['n'], o['surv'], o['tiltmax'], o['n_push']))
        for p in o['pushes']:
            print('   ', p)


if __name__ == '__main__':
    main()
