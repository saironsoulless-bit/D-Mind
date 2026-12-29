"""diag_t2_alt_strict.py — честная проверка: есть ли в T2/T2b ck100k НАСТОЯЩИЕ шаги в свободном ходе?
Смотрю: доля кадров single-support, число сегментов single-support >5 кадров, alt_filt (смена L/R),
перенос стопы относительно root (step length), подъём стопы в эти сегменты.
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


def run(env, pol, steps=240):
    env._cache.clear(); env.set_clip(C.CLIP); env.reset(frame=0)
    p0 = env.d.qpos[[0, 2]].copy()
    segs = []; cur = None; cnt = 0
    sing = 0; single_samples = []; lift = []
    n = 0
    for k in range(steps):
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi)); n += 1
        lc, rc = foot_contacts(env)
        s = 'L' if (lc and not rc) else ('R' if (rc and not lc) else None)
        if s is not None:
            sing += 1; single_samples.append(k)
            if s == cur: cnt += 1
            else:
                if cur is not None and cnt > 5: segs.append((cur, cnt))
                cur = s; cnt = 1
        else:
            if cur is not None and cnt > 5: segs.append((cur, cnt))
            cur = None; cnt = 0
        ys = env._sole_heights(env.d)
        l = [ys[i] for i, g in enumerate(env._sole) if 'Left' in env.m.geom(g).name]
        r = [ys[i] for i, g in enumerate(env._sole) if 'Right' in env.m.geom(g).name]
        lift.append(max(float(np.min(l)), float(np.min(r))))
        _, quat, tilt, _ = env.model_state()
        if env.d.qpos[1] < .6 or torso_up_y(quat) < .80: break
    alt = sum(1 for a_, b_ in zip(segs, segs[1:]) if a_[0] != b_[0])
    return dict(n=n, surv=round(n / 30, 2), single_frames=sing,
                single_frac=round(sing / max(1, n), 2),
                n_segments_gt5=len(segs), segs=segs[:8],
                alt_filt=alt, lift_max=round(float(max(lift)), 3),
                disp=round(float(np.linalg.norm(env.d.qpos[[0, 2]] - p0)), 2))


if __name__ == '__main__':
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= .3; r.damper *= .3; r.vest_k *= .3
    out = {}
    for f in ('ppo_capture_t2.pt', 'ppo_capture_t2b_ck100k.pt', 'ppo_vel_shape_2e_ck200k.pt'):
        pol, _ = load_policy(os.path.join(BC, f))
        o = run(env, pol); out[f] = o
        print('%-30s %s' % (f, o), flush=True)
    json.dump(out, open(os.path.join(BC, 'diag_t2_alt_strict.json'), 'w'), indent=1)
