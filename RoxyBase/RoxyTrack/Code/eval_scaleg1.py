"""eval_scaleg1.py — eval/GIF для Диагностики 2 (scaleg1 XML: масса .3, force ×2, gain 15°) с leg-only маской."""
import sys, os, json
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_scaleg1.xml')
import numpy as np, torch
from track_env import RoxyTrackEnv
from eval_vel import load_pol
from eval_shape_sole import foot_heights
from ppo_vel import foot_contacts, yaw_of

BC = os.path.join(os.path.dirname(HERE), 'Data', 'bc')


def main(ckf, n_ep=3, steps=450):
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    m = env.m
    names = [m.actuator(i).name for i in range(m.nu)]
    mask = np.array([('_leg_' in n or '_Knee_' in n or '_Foot_' in n) for n in names], dtype=bool)
    pol, ck = load_pol(os.path.join(BC, ckf))
    allout = []
    for ep in range(n_ep):
        env._cache.clear(); env.set_clip(os.path.join(BC, 'stand_work_clip_15s.npz')); env.reset(frame=0)
        q0 = env.d.qpos.copy()
        locked = np.array([q0[m.jnt_qposadr[int(m.actuator_trnid[i, 0])]] for i in range(m.nu)], dtype=np.float64)
        p0 = env.d.qpos[[0, 2]].copy(); yaw0 = yaw_of(env.d.qpos[3:7])
        vv = []; tt = []; ll = []; alt = 0; last = None; sl = []; prevg = None; both = 0
        for k in range(steps):
            with torch.no_grad():
                a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
            a = np.where(mask, a, locked)
            env.step(np.clip(a, env.lo, env.hi))
            hl, hr = foot_heights(env); ll.append(max(hl, hr))
            _, q, tilt, _ = env.model_state(); tt.append(float(tilt))
            vfwd = float(env.d.qvel[0]) * np.sin(yaw0) + float(env.d.qvel[2]) * np.cos(yaw0); vv.append(vfwd)
            lc, rc = foot_contacts(env)
            if lc and rc: both += 1
            gp = env.d.geom_xpos.copy(); sv = 0.0
            if prevg is not None:
                for gi in env._sole:
                    nm = m.geom(gi).name
                    if ('Left' in nm and not lc) or ('Right' in nm and not rc): continue
                    sv = max(sv, float(np.hypot(gp[gi][0] - prevg[gi][0], gp[gi][2] - prevg[gi][2]) / env.dt_ctrl))
            prevg = gp; sl.append(sv)
            s = 'L' if (lc and not rc) else ('R' if (rc and not lc) else None)
            if s is not None and last is not None and s != last: alt += 1
            if s is not None: last = s
            if env.d.qpos[1] < 0.6 or float(tilt) >= 45.0: break
        o = dict(ckpt=ckf, surv=round(len(vv) / 30, 2), vfwd=round(float(np.mean(vv)), 3),
                 disp=round(float(np.linalg.norm(env.d.qpos[[0, 2]] - p0)), 3), tilt_mean=round(float(np.mean(tt)), 1),
                 tilt_max=round(float(np.max(tt)), 1), alt=alt, lift=round(float(np.max(ll)), 3),
                 slide=round(float(np.mean(sl)), 3), both=both)
        print(json.dumps(o)); allout.append(o)
    return allout


if __name__ == '__main__':
    res = {}
    for c in sys.argv[1:]:
        res[c] = main(c, n_ep=1)
    json.dump(res, open(os.path.join(BC, 'eval_scaleg1.json'), 'w'), indent=1)
