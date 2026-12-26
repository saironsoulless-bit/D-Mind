"""cpg_abduction.py — CPG Matsuoka + hip-abduction осциллятор (боковой перенос веса), standalone.

Основная фаза: CpgStepper (фаза A, hip 46/knee 100/kt .12, 5 с).
Абдукция: осциллятор по фазе CPG, в противофазе к основной (когда нога в swing — переносим вес на опорную).
    let_Z = q_work[Left_leg_Z]  + A_ab * (sin-волна)
    right_Z = q_work[Right_leg_Z] − A_ab * (sin-волна)
(знаки: Left_leg_Z + → стопа влево наружу; Right_leg_Z + → стопа вправо внутрь;
 поэтому +A на Left и −A на Right даёт разведение (abduction) обеих ног в фазе противостояния).

Сканируем A_ab 8–16°, фазу/знак, kt.
"""
import sys, json, os
sys.path.insert(0, r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv
from cpg import CpgMatsuoka
from cpg_walk import CpgStepper, MEAN_L, MEAN_R

ROOT = r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'; BC = os.path.join(ROOT, 'Data', 'bc')


def make_env():
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    return env


def run_abduction(env, hip_deg=46.0, knee_deg=100.0, kt=0.12, ab_deg=12.0, ab_sign=1, sub=8,
                  seconds=5.0, pre=0):
    qw = np.load(os.path.join(BC, 'q_rest_work.npy'))
    names = [j['name'] for j in env.r.joints]; idx = {n: i for i, n in enumerate(names)}
    env._cache.clear(); env.set_clip(os.path.join(BC, 'stand_work_clip.npz')); env.reset(frame=0)
    c = CpgMatsuoka(hip_amp_deg=1.0, knee_amp_deg=1.0)
    n = 0; hL = []; hR = []; kL = []; kR = []; tl = []; hs = []; nc = []; abL = []; abR = []
    ab = np.radians(ab_deg)
    for k in range(int(seconds * 30)):
        for s in range(sub):
            a, b = c.step(1.0 / 30.0 / sub)
        sL = a - MEAN_L; sR = b - MEAN_R
        ctrl = qw.copy()
        ctrl[idx['Left_leg_X']] -= np.radians(hip_deg / 2.0) * sL
        ctrl[idx['Right_leg_X']] -= np.radians(hip_deg / 2.0) * sR
        ctrl[idx['Left_Knee_X']] -= np.radians(knee_deg / 2.0) * sL
        ctrl[idx['Right_Knee_X']] -= np.radians(knee_deg / 2.0) * sR
        # abduction: sin-волна о фазы (a−mean) — противофаза по ногам
        w = ab_sign * ab * sL
        ctrl[idx['Left_leg_Z']] += w
        ctrl[idx['Right_leg_Z']] -= w
        _, quat, td, _ = env.model_state()
        ctrl[idx['Left_Foot_X']] += kt * td * 0.01
        ctrl[idx['Right_Foot_X']] += kt * td * 0.01
        env.step(np.clip(ctrl, env.lo, env.hi)); n += 1
        q = env.d.qpos[env.qadr]
        hL.append(float(q[idx['Left_leg_X']])); hR.append(float(q[idx['Right_leg_X']]))
        kL.append(float(q[idx['Left_Knee_X']])); kR.append(float(q[idx['Right_Knee_X']]))
        abL.append(float(q[idx['Left_leg_Z']])); abR.append(float(q[idx['Right_leg_Z']]))
        _, quat, t, _ = env.model_state(); tl.append(t); hs.append(float(env.d.qpos[1]))
        nc.append(env.policy_ncon())
        if env.d.qpos[1] < 0.6: break
    hL = np.array(hL); hR = np.array(hR); kL = np.array(kL); kR = np.array(kR)
    abL = np.array(abL); abR = np.array(abR)
    corr = float(np.corrcoef(hL, hR)[0, 1]) if hL.std() > 1e-6 and hR.std() > 1e-6 else float('nan')
    return dict(surv=round(n / 30.0, 2), hip_amp_L=round(float(np.degrees(hL.max() - hL.min())), 1),
                hip_amp_R=round(float(np.degrees(hR.max() - hR.min())), 1),
                knee_amp_L=round(float(np.degrees(kL.max() - kL.min())), 1),
                knee_amp_R=round(float(np.degrees(kR.max() - kR.min())), 1),
                corr_hipLR=round(corr, 2),
                abduction_amp_L=round(float(np.degrees(abL.max() - abL.min())), 1),
                abduction_amp_R=round(float(np.degrees(abR.max() - abR.min())), 1),
                tilt_mean=round(float(np.mean(tl)), 1), tilt_max=round(float(np.max(tl)), 1),
                h_min=round(float(np.min(hs)), 3), ncon_mean=round(float(np.mean(nc)), 2), ncon_min=int(np.min(nc)))


if __name__ == '__main__':
    env = make_env()
    res = []
    for ab_deg in (0.0, 8.0, 10.0, 12.0, 14.0, 16.0):
        for sgn in (1, -1):
            d = run_abduction(env, ab_deg=ab_deg if ab_deg > 0 else 0.0, ab_sign=sgn)
            d.update(ab_deg=ab_deg, ab_sign=sgn)
            res.append(d)
            print('ab %4.1f sgn %+d: surv %.2f hipamp %.1f/%.1f kneeamp %.1f/%.1f corr %.2f abamp %.1f/%.1f tilt %.1f ncon %.2f' % (
                ab_deg, sgn, d['surv'], d['hip_amp_L'], d['hip_amp_R'], d['knee_amp_L'], d['knee_amp_R'],
                d['corr_hipLR'], d['abduction_amp_L'], d['abduction_amp_R'], d['tilt_mean'], d['ncon_mean']), flush=True)
    json.dump(res, open(os.path.join(BC, 'cpg_abduction_scan.json'), 'w'), indent=1)
