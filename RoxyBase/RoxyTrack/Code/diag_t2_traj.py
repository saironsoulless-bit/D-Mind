"""diag_t2_traj.py — профиль свободного хода T2 (без толчка): скорость, опора, tilt по времени."""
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


def traj(env, pol, steps=240):
    env._cache.clear(); env.set_clip(C.CLIP); env.reset(frame=0)
    p0 = env.d.qpos[[0, 2]].copy(); out = []
    for k in range(steps):
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi))
        lc, rc = foot_contacts(env)
        s = 'L' if (lc and not rc) else ('R' if (rc and not lc) else None)
        pos, quat, tilt, _ = env.model_state()
        out.append(dict(k=k, t=round(k / 30, 2), vz=round(float(env.d.qvel[2]), 2),
                        z=round(float(env.d.qpos[2] - p0[1]), 3), single=s, tilt=round(float(tilt), 1),
                        h=round(float(env.d.qpos[1]), 3),
                        fy=[round(float(pos[env._bids[__import__('roxy_model').NAMES.index('Left Foot')], 1]), 3),
                            round(float(pos[env._bids[__import__('roxy_model').NAMES.index('Right Foot')], 1]), 3)]))
        if env.d.qpos[1] < .6 or torso_up_y(quat) < .80: break
    return out


if __name__ == '__main__':
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= .3; r.damper *= .3; r.vest_k *= .3
    for f in ('ppo_capture_t2.pt', 'ppo_capture_t2b_ck100k.pt'):
        pol, _ = load_policy(os.path.join(BC, f))
        out = traj(env, pol)
        n = len(out)
        print('==', f, 'n', n)
        for i in range(0, n, 5):
            o = out[i]
            print('t %5.2f vz %+5.2f z %5.2f %s tilt %4.1f h %.3f fy %.2f %.2f' % (
                o['t'], o['vz'], o['z'], str(o['single']), o['tilt'], o['h'], o['fy'][0], o['fy'][1]))
        json.dump(out, open(os.path.join(BC, 'diag_t2_traj_%s.json' % f.replace('.pt', '')), 'w'), indent=1)
