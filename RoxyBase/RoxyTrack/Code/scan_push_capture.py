"""scan_push_capture.py — какой толчок (Н·с) реально требует шага: ξ выходит из опоры?

Стоящая distill_policy на stand_work_clip_15s: толчок в момент 0.5 с (случайный азимут),
затем 3 с. Метрики: ξ-margin до/после, выжила ли, сколько смен single-support (шагов),
ξ в опоре после толчка.
"""
import sys, os, json
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import numpy as np, torch, math, mujoco
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
from track_env import RoxyTrackEnv
from ppo_vel import foot_contacts
from ppo_track2 import torso_up_y
from eval_ramp import load_policy
import diag_xi_capture as DX

BC = os.path.join(os.path.dirname(HERE), 'Data', 'bc')
CLIP = os.path.join(BC, 'stand_work_clip_15s.npz')
MASS = 96.74


def run(env, pol, J, az, seed=0, steps=120, t_push=15):
    env._cache.clear(); env.set_clip(CLIP); env.reset(frame=0)
    lc_p, rc_p = foot_contacts(env)
    pushed = False; rec=[]; n_alt=0; last=None
    for k in range(steps):
        if k == t_push and J > 0:
            env.d.qvel[0] += J * math.cos(az) / MASS
            env.d.qvel[2] += J * math.sin(az) / MASS
            pushed = True
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi))
        com, v, xi, w0 = DX.com_xi(env)
        pts = DX.support_pts(env)
        m = DX.margin(xi, pts)
        lc, rc = foot_contacts(env)
        s = 'L' if (lc and not rc) else ('R' if (rc and not lc) else None)
        if s is not None:
            if last is not None and s != last: n_alt += 1
            last = s
        rec.append(m)
        _, quat, tilt, _ = env.model_state()
        if env.d.qpos[1] < 0.6 or torso_up_y(quat) < 0.80:
            break
    return dict(J=J, az=round(math.degrees(az),0), n=len(rec), surv=round(len(rec)/30.0,2),
                alt=n_alt, m_before=(round(rec[t_push-1],3) if len(rec)>t_push else None),
                m_min=round(min(rec[pushed:] or [9]),3) if pushed else None,
                m_after_thru=(round(float(np.mean(rec[t_push+15:])),3) if len(rec)>t_push+15 else None),
                pct_out=(round(float(np.mean(np.array(rec[t_push:])<=0)),2) if len(rec)>t_push else None))


if __name__ == '__main__':
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= .3; r.damper *= .3; r.vest_k *= .3
    pol, ck = load_policy(os.path.join(BC, 'distill_policy.pt'))
    out = []
    for J in (0, 5, 10, 20, 30, 40, 50, 60, 80, 100):
        for az in (0.0, math.pi/2, math.pi):
            o = run(env, pol, J, az); out.append(o)
            print(o, flush=True)
    json.dump(out, open(os.path.join(BC, 'scan_push_capture.json'), 'w'), indent=1)
