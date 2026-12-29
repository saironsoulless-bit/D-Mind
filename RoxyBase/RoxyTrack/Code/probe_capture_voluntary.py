"""probe_capture_voluntary.py — 2 дешёвых теста стратегии:
  (A) умеет ли capture-политика идти САМА (без толчка) — стойка → 6 с, alt, скорость, сдвиг;
  (B) что она делает на walking-клипе (21 клип × 1 эп. детерминированно): шаги, vfwd, surv.
Это отвечает: capture-навык = рефлекс восстановления или годный генератор шага.
"""
import sys, os, json
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import numpy as np, torch
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
from track_env import RoxyTrackEnv
from ppo_vel import foot_contacts, yaw_of
from ppo_track2 import torso_up_y
from eval_ramp import load_policy, THRESH
import ppo_capture_step as C

BC = C.BC
CANDS = json.load(open(os.path.join(BC, 'stable_candidates_v2.json'), encoding='utf-8'))['selected_clips']


def run_no_push(env, pol, steps=180):
    env._cache.clear(); env.set_clip(C.CLIP); env.reset(frame=0)
    p0 = env.d.qpos[[0, 2]].copy(); last = None; alt = 0; seg = 0
    n = 0; vv = []
    for k in range(steps):
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi)); n += 1
        lc, rc = foot_contacts(env)
        s = 'L' if (lc and not rc) else ('R' if (rc and not lc) else None)
        if s is not None:
            if s == last: seg += 1
            else:
                if last is not None and seg > 5: alt += 1
                last = s; seg = 1
        else:
            if last is not None and seg > 5: alt += 1
            last = None; seg = 0
        vv.append(float(env.d.qvel[2]))
        _, quat, tilt, _ = env.model_state()
        if env.d.qpos[1] < .6 or torso_up_y(quat) < .80: break
    disp = float(np.linalg.norm(env.d.qpos[[0, 2]] - p0))
    return dict(n=n, surv=round(n / 30, 2), alt=alt, disp=round(disp, 2), vfwd=round(float(np.mean(vv)), 3),
                fell=bool(n < steps))


def run_walk_clip(env, pol, npz, f0=0, max_steps=150):
    env._cache.clear(); env.set_clip(npz); env.reset(frame=f0)
    p0 = env.d.qpos[[0, 2]].copy(); yaw0 = yaw_of(env.d.qpos[3:7])
    last = None; seg = 0; alt = 0; n = 0; vv = []
    for k in range(max_steps):
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi)); n += 1
        lc, rc = foot_contacts(env)
        s = 'L' if (lc and not rc) else ('R' if (rc and not lc) else None)
        if s is not None:
            if s == last: seg += 1
            else:
                if last is not None and seg > 5: alt += 1
                last = s; seg = 1
        else:
            if last is not None and seg > 5: alt += 1
            last = None; seg = 0
        vv.append(float(env.d.qvel[0]) * np.sin(yaw0) + float(env.d.qvel[2]) * np.cos(yaw0))
        _, quat, tilt, _ = env.model_state()
        if env.d.qpos[1] < .6 or torso_up_y(quat) < .80: break
    disp = float(np.linalg.norm(env.d.qpos[[0, 2]] - p0))
    return dict(n=n, surv=round(n / 30, 2), alt=alt, disp=round(disp, 2), vfwd=round(float(np.mean(vv)), 3))


if __name__ == '__main__':
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= .3; r.damper *= .3; r.vest_k *= .3
    out = {}
    for name, f in (('capture_final', 'ppo_capture_step.pt'), ('stage2e_base', 'ppo_vel_shape_2e_ck200k.pt')):
        pol, _ = load_policy(os.path.join(BC, f))
        a = run_no_push(env, pol)
        nb = [run_walk_clip(env, pol, c['npz'], f0=min(40, c['T'] - 3)) for c in CANDS]
        sm = dict(n_ep=len(nb), surv=round(float(np.mean([x['surv'] for x in nb])), 2),
                  alt=round(float(np.mean([x['alt'] for x in nb])), 2),
                  vfwd=round(float(np.mean([x['vfwd'] for x in nb])), 3),
                  disp=round(float(np.mean([x['disp'] for x in nb])), 2))
        out[name] = dict(no_push=a, walk=sm)
        print('%-14s NO-PUSH %s | WALK(21clips) %s' % (name, a, sm), flush=True)
    json.dump(out, open(os.path.join(BC, 'probe_capture_voluntary.json'), 'w'), indent=1)
