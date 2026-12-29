"""diag_t3_lean_reward.py — какие термы награды работают в фазе «наклона на двух стопах»
(после 3 шагов) при свободном ходе T3 ck151k: r_vel, r_ds, r_xi, alive, tilt — вклад по фазам.
"""
import sys, os, json
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import numpy as np, torch, math
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
from track_env import RoxyTrackEnv
from ppo_vel import foot_contacts
from ppo_track2 import torso_up_y
from eval_ramp import load_policy
import ppo_capture_step as C

BC = C.BC
W = dict(alive=0.5, tilt=0.3, vel=0.5, slide=0.8, ds=0.4, xi=0.3, alt=0.5, step=2.0)


def run(env, pol, f, steps=240):
    env._cache.clear(); env.set_clip(C.CLIP); env.reset(frame=0)
    p0 = env.d.qpos[[0, 2]].copy()
    single = []; both = []; tile = []; valive = []; vvel = []; vds = []; vxi = []; vslide = []
    for k in range(steps):
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi))
        lc, rc = foot_contacts(env)
        s = 'L' if (lc and not rc) else ('R' if (rc and not lc) else None)
        single.append(s is not None); both.append(lc and rc)
        _, quat, tilt, _ = env.model_state(); tile.append(float(tilt))
        alive = 1.0 if (env.d.qpos[1] >= .6 and torso_up_y(quat) >= .8) else 0.0; valive.append(alive)
        vproj = float(env.d.qvel[0]) * 0.0 + float(env.d.qvel[2])
        vvel.append(float(np.clip(1 - abs(vproj - 0.3) / 0.3, 0, 1)))
        vds.append(-1.0 if (both[-1] and vproj > 0.1) else 0.0)
        vxi.append(1.0 if (single[-1] or both[-1]) else 0.0)   # placeholder
        gpos = env.d.geom_xpos.copy()
        if k == 0: prevg = gpos
        fsL = fsR = 0.0
        for gi in env._sole:
            nm = env.m.geom(gi).name
            dv = np.hypot(gpos[gi][0] - prevg[gi][0], gpos[gi][2] - prevg[gi][2]) / env.dt_ctrl
            if 'Left' in nm: fsL = max(fsL, dv)
            else: fsR = max(fsR, dv)
        prevg = gpos
        vslide.append(-max(0.0, max(fsL if lc else 0.0, fsR if rc else 0.0) - 0.1))
        if env.d.qpos[1] < .6 or torso_up_y(quat) < .80: break
    n = k + 1
    b = np.array(both); v = np.array(vvel); d = np.array(vds); t = np.array(tile)
    # фазы: шаги (до первого both после шагов) и наклон (both)
    first_both = int(np.argmax(b)) if b.any() else n
    def mm(x, mask): return round(float(x[mask].mean()), 3) if mask.any() else None
    out = dict(n=n, surv=round(n / 30, 2), first_both_k=first_both,
               step_phase=dict(n=first_both, vvel=mm(v, np.arange(n) < first_both),
                               tilt=mm(t, np.arange(n) < first_both)),
               lean_phase=dict(n=int(b.sum()), frac_both=round(float(b.mean()), 2),
                               vvel=mm(v, b), vds=mm(d, b), tilt=mm(t, b),
                               alive=mm(np.array(valive), b),
                               slide=mm(np.array(vslide), b)))
    return out


if __name__ == '__main__':
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= .3; r.damper *= .3; r.vest_k *= .3
    out = {}
    for f in ('ppo_capture_t3_ck151k.pt', 'ppo_capture_t2.pt'):
        pol, _ = load_policy(os.path.join(BC, f))
        out[f] = run(env, pol, f)
        print(f, out[f], flush=True)
    json.dump(out, open(os.path.join(BC, 'diag_t3_lean_reward.json'), 'w'), indent=1)
