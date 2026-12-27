"""eval_ckpt_stand.py — короткая оценка чекпоинта на стойке: surv, vfwd, tilt, lift, alt, both."""
import sys, os
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
import numpy as np, torch
from track_env import RoxyTrackEnv
from eval_vel import load_pol
from eval_shape_sole import foot_heights

BC = os.path.join(os.path.dirname(HERE), 'Data', 'bc')


def main(path):
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    pol, ck = load_pol(path)
    env._cache.clear(); env.set_clip(os.path.join(BC, 'stand_work_clip.npz')); env.reset(frame=0)
    vv = []; tt = []; ll = []; alt = 0; last = None; both = 0; n = 0
    for k in range(150):
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi))
        hl, hr = foot_heights(env); ll.append(max(hl, hr))
        _, quat, tilt, _ = env.model_state(); tt.append(float(tilt))
        w, x, y, z = env.d.qpos[3:7]; yaw = float(np.arctan2(2 * (w * y + x * z), 1 - 2 * (y * y + z * z)))
        vv.append(float(env.d.qvel[0]) * np.sin(yaw) + float(env.d.qvel[2]) * np.cos(yaw))
        lc = hl < 0.005; rc = hr < 0.005
        if lc and rc: both += 1
        s = 'L' if (lc and not rc) else ('R' if (rc and not lc) else None)
        if s is not None and last is not None and s != last: alt += 1
        if s is not None: last = s
        n += 1
        if env.d.qpos[1] < 0.6: break
    print('%-32s surv %.2f vfwd %.3f tilt %.1f lift %.3f alt %d both %d/%d' % (
        os.path.basename(path), n / 30, np.mean(vv), np.mean(tt), max(ll), alt, both, n))


if __name__ == '__main__':
    for p in sys.argv[1:]:
        main(p)
