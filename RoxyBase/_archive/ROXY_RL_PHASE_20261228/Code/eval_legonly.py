"""eval_legonly.py — eval leg-only политики С МАСКОЙ (14/48 активны, остальные — поза стойки).

Метрики: surv, vfwd (vprog), disp, slide, alt_filt, lift, tilt, both; GIF + Player JSON.
"""
import sys, os, json
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
import numpy as np
import torch
from track_env import RoxyTrackEnv
from eval_vel import load_pol
from eval_shape_sole import foot_heights
from ppo_vel import foot_contacts, yaw_of

BC = os.path.join(os.path.dirname(HERE), 'Data', 'bc')


def leg_mask(m):
    names = [m.actuator(i).name for i in range(m.nu)]
    return np.array([('_leg_' in n or '_Knee_' in n or '_Foot_' in n) for n in names], dtype=bool)


def eval_ckpt(ckf, n_ep=1, steps=450, seed=0, save_gif=False, tag=None):
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    m = env.m
    mask = leg_mask(m)
    pol, ck = load_pol(os.path.join(BC, ckf))
    outs = []
    for ep in range(n_ep):
        rng = np.random.default_rng(seed + ep)
        env._cache.clear(); env.set_clip(os.path.join(BC, 'stand_work_clip_15s.npz')); env.reset(frame=0)
        # locked control values from stance qpos (start of episode)
        q0 = env.d.qpos.copy()
        locked = np.zeros(m.nu); 
        for i in range(m.nu):
            j = int(m.actuator_trnid[i, 0]); locked[i] = q0[m.jnt_qposadr[j]]
        p0 = env.d.qpos[[0, 2]].copy(); yaw0 = yaw_of(env.d.qpos[3:7])
        vv = []; tt = []; ll = []; alt = 0; last = None; both = 0; sl = []; prevg = None
        frames = []
        for k in range(steps):
            with torch.no_grad():
                a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
            a = np.where(mask, a, locked)
            env.step(np.clip(a, env.lo, env.hi))
            hl, hr = foot_heights(env); ll.append(max(hl, hr))
            _, quat, tilt, _ = env.model_state(); tt.append(float(tilt))
            yaw = yaw_of(env.d.qpos[3:7])
            vfwd = float(env.d.qvel[0]) * np.sin(yaw0) + float(env.d.qvel[2]) * np.cos(yaw0)
            vv.append(vfwd)
            lc, rc = foot_contacts(env)
            gp = env.d.geom_xpos.copy(); sv = 0.0
            if prevg is not None:
                for gi in env._sole:
                    nm = env.m.geom(gi).name
                    if ('Left' in nm and not lc) or ('Right' in nm and not rc): continue
                    dv = float(np.hypot(gp[gi][0] - prevg[gi][0], gp[gi][2] - prevg[gi][2]) / env.dt_ctrl)
                    if dv > sv: sv = dv
            prevg = gp; sl.append(sv)
            if lc and rc: both += 1
            s = 'L' if (lc and not rc) else ('R' if (rc and not lc) else None)
            if s is not None and last is not None and s != last: alt += 1
            if s is not None: last = s
            if save_gif:
                frames.append((env.d.qpos.copy(), np.asarray(quat).copy(), float(vfwd), float(tilt), int(alt)))
            if env.d.qpos[1] < 0.6 or float(tilt) >= 45.0: break
        dist = float(np.linalg.norm(env.d.qpos[[0, 2]] - p0))
        o = dict(ckpt=ckf, surv=round(len(vv) / 30, 2), vfwd=round(float(np.mean(vv)), 3),
                 disp=round(dist, 3), tilt_mean=round(float(np.mean(tt)), 1), tilt_max=round(float(np.max(tt)), 1),
                 alt=alt, lift=round(float(np.max(ll)), 3), slide=round(float(np.mean(sl)), 3), both=both)
        print(json.dumps(o)); outs.append(o)
    return outs


if __name__ == '__main__':
    for c in sys.argv[1:]:
        eval_ckpt(c, n_ep=1)
