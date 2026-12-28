"""eval_recov2_big.py — 30 эпизодов с recov2-механикой: recovery rate, surv, disp, slide, alt_f, tilt_max.

Сравнение: recov2_run (400k), recov2_run_ck100k, recov2_run_ck200k, recov2_run_ck301k,
           stage2e baseline, recov2_smoke.
"""
import sys, os, json
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import numpy as np, torch
import eval_recov_baseline as E
from track_env import RoxyTrackEnv

CKS = (('recov2_400k', 'recov2_run.pt'), ('recov2_ck100k', 'recov2_run_ck100k.pt'),
       ('recov2_ck200k', 'recov2_run_ck200k.pt'), ('recov2_ck301k', 'recov2_run_ck301k.pt'),
       ('stage2e_base', 'ppo_vel_shape_2e_ck200k.pt'), ('recov2_smoke', 'recov2_smoke.pt'))


def main(n_ep=30):
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    rows = [{'clip_id': 'stand_work', 'npz': os.path.join(E.BC, 'stand_work_clip_15s.npz'), 'dataset': 'SOMA'}]
    out = {}
    for name, path in CKS:
        pol = E.load(path)
        sv = []; disp = []; sl = []; af = []; tm = []; nrec = 0; npush = 0
        for ep in range(n_ep):
            roll = E.P.ShapedRoll(env, rows, np.random.default_rng(900 + ep)); ob = roll.reset(rows)
            n = 0; sl_ep = []; tt = []
            while True:
                with torch.no_grad():
                    a = pol(torch.as_tensor(ob[None], dtype=torch.float32)).numpy()[0]
                ob, rew, term, trunc, info = roll.step(np.clip(a, env.lo, env.hi)); n += 1
                sl_ep.append(info.get('slide_v', 0.0)); tt.append(info['tilt'])
                if term or trunc: break
            sv.append(n / 30.0); disp.append(float(np.linalg.norm(env.d.qpos[[0, 2]] - roll.pos0)))
            sl.append(float(np.mean(sl_ep))); af.append(roll.n_alt_filt); tm.append(float(np.max(tt)))
            pl = [p for p in roll.push_log if 'recovered' in p]
            npush += len(pl); nrec += sum(1 for p in pl if p['recovered'])
        out[name] = dict(surv=round(float(np.mean(sv)), 2), recovery=round(nrec / max(1, npush), 3),
                         pushes=int(npush), disp=round(float(np.mean(disp)), 2), slide=round(float(np.mean(sl)), 3),
                         alt_filt=round(float(np.mean(af)), 1), tilt_max=round(float(np.max(tm)), 1), n_ep=n_ep)
        print('%-14s surv %.2f rec %.0f%% (%d/%d) disp %.2f slide %.3f alt_f %.1f tiltmax %.1f' % (
            name, out[name]['surv'], 100 * out[name]['recovery'], nrec, npush, out[name]['disp'],
            out[name]['slide'], out[name]['alt_filt'], out[name]['tilt_max']), flush=True)
    json.dump(out, open(os.path.join(E.BC, 'eval_recov2_big.json'), 'w'), indent=1)


if __name__ == '__main__':
    main()
