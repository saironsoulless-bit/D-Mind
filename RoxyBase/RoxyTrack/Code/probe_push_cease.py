"""probe_push_cease.py — тест теории: «ходьба = цепочка захватов».
Толчки идут (J=20 каждые 1.2 с) до t0, потом ПРЕКРАЩАЮТСЯ. Меряем: продолжает ли политика
шагать после последнего толчка (vfwd, disp, alt в окне после t0).
Если да — движок (инициация) уже есть, не хватает только регулятора скорости/ритма.
Если нет — ходьба не «продолжение», нужен отдельный механизм инициации.
"""
import sys, os, json
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import numpy as np, torch
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
from track_env import RoxyTrackEnv
from ppo_vel import foot_contacts
from ppo_track2 import torso_up_y
from eval_ramp import load_policy
import ppo_capture_step as C

BC = C.BC
MASS = 96.74


def run(env, pol, J=20.0, interval=36, t_zero=110, n=300):
    """толчки до кадра t_zero, потом 0."""
    env._cache.clear(); env.set_clip(C.CLIP); env.reset(frame=0)
    p0 = env.d.qpos[[0, 2]].copy()
    last = None; seg = 0; alt = 0; vv = []; vv_after = []
    for k in range(n):
        if k >= 15 and (k - 15) % interval == 0 and k < t_zero:
            env.d.qvel[2] += J / MASS
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi))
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
        if k >= t_zero: vv_after.append(float(env.d.qvel[2]))
        _, quat, tilt, _ = env.model_state()
        if env.d.qpos[1] < .6 or torso_up_y(quat) < .80: break
    nk = k + 1
    return dict(n=nk, surv=round(nk / 30, 2), alt=alt,
                vfwd_all=round(float(np.mean(vv)), 3),
                vfwd_after=(round(float(np.mean(vv_after)), 3) if vv_after else None),
                after_frames=len(vv_after),
                disp=round(float(np.linalg.norm(env.d.qpos[[0, 2]] - p0)), 2))


if __name__ == '__main__':
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= .3; r.damper *= .3; r.vest_k *= .3
    pol, _ = load_policy(os.path.join(BC, 'ppo_capture_step.pt'))
    out = {}
    for t_zero in (36, 72, 110, 150):
        o = run(env, pol, t_zero=t_zero); out[str(t_zero)] = o
        print('push until frame %3d ->' % t_zero, o, flush=True)
    json.dump(out, open(os.path.join(BC, 'probe_push_cease.json'), 'w'), indent=1)
