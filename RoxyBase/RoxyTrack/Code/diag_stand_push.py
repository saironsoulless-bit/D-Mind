"""diag_stand_push.py — умеет ли 'стоящая' политика (distill, zero) ЛОВИТЬ толчок 2–5 Н·с?

Тот же толчок и та же стойка, что в v2-ране: stand_work_clip_15s, рефлексы .3×, 1 толчок
через 1 c (равномерно 2–5 Н·с, случайный азимут), смотрим: выжила ли 2 c после толчка (h≥.6,
tilt<45), вернулась ли tilt<25, пик tilt.
"""
import sys, os, json
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import numpy as np, torch
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
from track_env import RoxyTrackEnv
from eval_vel import load_pol

BC = os.path.join(os.path.dirname(HERE), 'Data', 'bc')
CLIP = os.path.join(BC, 'stand_work_clip_15s.npz')
MASS = 96.74


def run(env, pol, ep_seed):
    rng = np.random.default_rng(ep_seed)
    env._cache.clear(); env.set_clip(CLIP); env.reset(frame=0)
    tilt0 = float(env.model_state()[2])
    push_t = int(30 * rng.uniform(0.8, 1.4))          # как в v2: 0.8–1.4 c
    J = float(rng.uniform(2.0, 5.0)); az = float(rng.uniform(0, 2 * np.pi))
    pushed = False; tilt_peak = tilt0; n = 0; after = 0
    tilt_after_2s = None
    for k in range(450):
        if not pushed and k == push_t:
            env.d.qvel[0] += J * np.cos(az) / MASS
            env.d.qvel[2] += J * np.sin(az) / MASS
            pushed = True; t_push = k
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi)); n += 1
        tilt = float(env.model_state()[2]); tilt_peak = max(tilt_peak, tilt)
        if pushed: after = k - t_push + 1
        if env.d.qpos[1] < 0.6 or tilt > 45:
            return dict(n=n, fall=True, tilt0=round(tilt0, 1), push_J=round(J, 2), push_t=round(t_push / 30, 2),
                        tilt_peak=round(tilt_peak, 1), alive_after_push_s=round(after / 30, 2),
                        recovered_2s=False, tilt_at_end=round(tilt, 1))
        if pushed and after == 60:
            tilt_after_2s = tilt
            alive = (tilt < 25.0)
            return dict(n=n, fall=False, tilt0=round(tilt0, 1), push_J=round(J, 2), push_t=round(t_push / 30, 2),
                        tilt_peak=round(tilt_peak, 1), alive_after_push_s=2.0, recovered_2s=bool(alive),
                        tilt_at_end=round(tilt, 1))
    return dict(n=n, fall=False, tilt0=round(tilt0, 1), push_J=round(J, 2), push_t=round(t_push / 30, 2),
                tilt_peak=round(tilt_peak, 1), alive_after_push_s=round(after / 30, 2),
                recovered_2s=bool(tilt_after_2s is not None and tilt_after_2s < 25), tilt_at_end=round(float(env.model_state()[2]), 1))


def main():
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    out = {}
    for ck in ('distill_policy.pt', 'zero_work_baked.pt'):
        pol, _ = load_pol(os.path.join(BC, ck))
        rows = [run(env, pol, 7000 + e) for e in range(10)]
        ok = sum(1 for x in rows if x['recovered_2s'])
        surv = sum(1 for x in rows if not x['fall'])
        out[ck] = dict(rows=rows, recovered=ok, survived_push=surv, n=len(rows))
        print('%-24s recovered_2s %d/%d, survived2s %d/%d' % (ck, ok, len(rows), surv, len(rows)), flush=True)
        for x in rows:
            print('   ', x)
    json.dump(out, open(os.path.join(BC, 'diag_stand_push.json'), 'w'), indent=1)


if __name__ == '__main__':
    main()
