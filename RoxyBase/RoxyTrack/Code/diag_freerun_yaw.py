"""diag_freerun_yaw.py — курс/скорость в добровольном ходе T2/T2b ck100k (без толчка)."""
import sys, os, json
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import numpy as np, torch
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
from track_env import RoxyTrackEnv
from ppo_vel import foot_contacts, yaw_of
from ppo_track2 import torso_up_y
from eval_ramp import load_policy
import ppo_capture_step as C

BC = C.BC


def run(env, pol, steps=240):
    env._cache.clear(); env.set_clip(C.CLIP); env.reset(frame=0)
    p0 = env.d.qpos[[0, 2]].copy(); yaw0 = float(yaw_of(env.d.qpos[3:7]))
    vx = []; yaws = []; tl = []
    for k in range(steps):
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi))
        vx.append(float(env.d.qvel[2])); yaws.append(float(yaw_of(env.d.qpos[3:7])))
        pos, quat, tilt, _ = env.model_state(); tl.append(float(tilt))
        if env.d.qpos[1] < .6 or torso_up_y(quat) < .80: break
    y = np.array(yaws); v = np.array(vx)
    return dict(n=k + 1, surv=round((k + 1) / 30, 2), vfwd=round(float(v.mean()), 3),
                yaw_end=round(float(np.degrees(y[-1] - yaw0)), 0),
                yaw_abs_mean=round(float(np.degrees(np.abs(y - yaw0)).mean()), 0),
                vmin=round(float(v.min()), 2), vmax=round(float(v.max()), 2),
                frac_neg=round(float((v < 0).mean()), 2), tilt_max=round(float(max(tl)), 1),
                disp=round(float(np.linalg.norm(env.d.qpos[[0, 2]] - p0)), 2))


if __name__ == '__main__':
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= .3; r.damper *= .3; r.vest_k *= .3
    out = {}
    for f in ('ppo_capture_t2.pt', 'ppo_capture_t2b_ck100k.pt', 'ppo_vel_shape_2e_ck200k.pt'):
        p = os.path.join(BC, f)
        pol, _ = load_policy(p)
        o = run(env, pol); out[f] = o
        print('%-28s %s' % (f, o), flush=True)
    json.dump(out, open(os.path.join(BC, 'diag_freerun_yaw.json'), 'w'), indent=1)
