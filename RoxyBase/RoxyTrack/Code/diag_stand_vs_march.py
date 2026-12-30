"""diag_stand_vs_march.py — различие «стоит» и «топтание» по сегментам single-support
для T3b final, T3c final, stage1 capture, T1b ck151k (без толчка, frame 0, до 8 с).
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
    single = []; both = 0; zz = []; tilt = []
    for k in range(steps):
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi))
        lc, rc = foot_contacts(env)
        s = 'L' if (lc and not rc) else ('R' if (rc and not lc) else None)
        single.append(s)
        both += 1 if (lc and rc) else 0
        zz.append(float(env.d.qpos[2] - p0[1])); tilt.append(float(env.model_state()[2]))
        _, quat, _, _ = env.model_state()
        if env.d.qpos[1] < .6 or torso_up_y(quat) < .80: break
    n = k + 1
    segs = []
    i = 0
    while i < n:
        if single[i] is None: i += 1; continue
        j = i
        while j < n and single[j] == single[i]: j += 1
        if j - i > 5: segs.append([single[i], j - i])
        i = j
    alt = sum(1 for a_, b_ in zip(segs, segs[1:]) if a_[0] != b_[0])
    return dict(n=n, surv=round(n / 30, 2), both=both, single=sum(1 for s in single if s),
                single_frac=round(sum(1 for s in single if s) / n, 2),
                alt_filt=alt, long_segs=segs[:10],
                z_end=round(zz[-1], 3), z_min=round(min(zz), 3), z_max=round(max(zz), 3),
                tilt_max=round(max(tilt), 1))


if __name__ == '__main__':
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= .3; r.damper *= .3; r.vest_k *= .3
    out = {}
    for f in ('ppo_capture_t3b.pt', 'ppo_capture_t3c.pt', 'ppo_capture_step.pt', 'ppo_capture_t1b_ck151k.pt',
              'ppo_capture_t3c_ck51k.pt', 'ppo_vel_shape_2e_ck200k.pt'):
        pol, _ = load_policy(os.path.join(BC, f))
        o = run(env, pol); out[f] = o
        print('%-30s %s' % (f, o), flush=True)
    json.dump(out, open(os.path.join(BC, 'diag_stand_vs_march.json'), 'w'), indent=1)
