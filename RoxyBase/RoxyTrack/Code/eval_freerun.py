"""eval_freerun.py — честный свободный ход БЕЗ толчка (главный вопрос: стала ли политика ходить сама).
Метрики: surv, vfwd (mean vproj по кадрам), disp (net), alt_filt (>5 кадров), slide, tilt max, lift.
30 эпизодов, детерминированно, stand_work_clip_15s, старт frame=0.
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


def run(env, pol, steps=180):
    env._cache.clear(); env.set_clip(C.CLIP); env.reset(frame=0)
    p0 = env.d.qpos[[0, 2]].copy()
    last = None; seg = 0; alt = 0; vv = []; tl = []; sl = []; hh = []
    prevg = None
    for k in range(steps):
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
        _, quat, tilt, fy = env.model_state(); tl.append(float(tilt))
        ys = env._sole_heights(env.d)
        l = [ys[i] for i, g in enumerate(env._sole) if 'Left' in env.m.geom(g).name]
        r = [ys[i] for i, g in enumerate(env._sole) if 'Right' in env.m.geom(g).name]
        hh.append(max(float(np.min(l)), float(np.min(r))))
        gpos = env.d.geom_xpos.copy()
        if prevg is not None:
            fsL = fsR = 0.0
            for gi in env._sole:
                nm = env.m.geom(gi).name
                dv = np.hypot(gpos[gi][0] - prevg[gi][0], gpos[gi][2] - prevg[gi][2]) / env.dt_ctrl
                if 'Left' in nm: fsL = max(fsL, dv)
                else: fsR = max(fsR, dv)
            sl.append(max(fsL if lc else 0.0, fsR if rc else 0.0))
        prevg = gpos
        if env.d.qpos[1] < .6 or torso_up_y(quat) < .80: break
    n = k + 1
    return dict(n=n, surv=round(n / 30.0, 2), vfwd=round(float(np.mean(vv)), 3),
                disp=round(float(np.linalg.norm(env.d.qpos[[0, 2]] - p0)), 2),
                alt=alt, slide=round(float(np.mean(sl)) if sl else 0.0, 3),
                tilt_max=round(max(tl), 1), lift=round(float(max(hh)), 3))


if __name__ == '__main__':
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= .3; r.damper *= .3; r.vest_k *= .3
    files = ['ppo_capture_step.pt', 'ppo_capture_t1b_ck151k.pt', 'ppo_capture_t2.pt',
             'ppo_capture_t2_ck100k.pt', 'ppo_capture_t2b_ck100k.pt', 'ppo_capture_t2b.pt',
             'ppo_vel_shape_2e_ck200k.pt']
    out = {}
    for f in files:
        p = os.path.join(BC, f)
        if not os.path.exists(p):
            print('MISSING', f); continue
        pol, _ = load_policy(p)
        o = run(env, pol)
        out[f] = o
        print('%-32s %s' % (f, o), flush=True)
    json.dump(out, open(os.path.join(BC, 'eval_freerun.json'), 'w'), indent=1)
