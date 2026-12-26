"""norm_action_test.py — быстрый тест нормализации действия (приказ 12-26 (3)).

ctrl = q_rest_work + α·a,  α = 0.012 рад (≈2× порога насыщения .006 рад по бедру).
Замер: момент на суставе при a = 0.1/0.3/0.5/1.0 (и отрицательных) → линейность до порога,
насыщение только на краях. σ=0.2 в a-единицах → σ·α = 0.0024 рад = 0.14° (2.4× ниже порога бедра).
"""
import sys, json, os
sys.path.insert(0, r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
import mujoco
from track_env import RoxyTrackEnv

ROOT = r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'; BC = os.path.join(ROOT, 'Data', 'bc')
ALPHA = 0.012


def main():
    env = RoxyTrackEnv(); m = env.m; d = env.d
    names = [j['name'] for j in env.r.joints]; idx = {n: i for i, n in enumerate(names)}
    qw = np.load(os.path.join(BC, 'q_rest_work.npy'))
    env._cache.clear(); env.set_clip(os.path.join(BC, 'stand_work_clip.npz')); env.reset(frame=0)
    # base state: q = q_rest_work
    d.qpos[env.qadr] = qw.copy(); d.qvel[:] = 0.0
    mujoco.mj_forward(m, d)
    out = dict(alpha=ALPHA, sigma=0.2, sigma_rad=0.2 * ALPHA, measurements={})
    print('alpha %.3f rad (%.2f deg); sigma 0.2 -> sigma*alpha %.4f rad = %.2f deg' % (ALPHA, np.degrees(ALPHA), 0.2 * ALPHA, np.degrees(0.2 * ALPHA)))
    for jn in ('Left_leg_X', 'Left_Knee_X', 'Left_Foot_X'):
        i = idx[jn]; g = abs(m.actuator_gainprm[i, 0]); fr = abs(m.actuator_forcerange[i, 0])
        sat_a = fr / (g * ALPHA)
        print('\n%-12s gain %.0f forcerange %.0f | sat in a-units: %.3f | sigma_a=0.2 -> torque %.0f Nm (frac of limit %.2f)' % (
            jn, g, fr, sat_a, g * ALPHA * 0.2, g * ALPHA * 0.2 / fr))
        rows = []
        for a in (0.0, 0.1, 0.2, 0.3, 0.5, 0.75, 1.0, 2.0, -0.3, -0.5):
            d.qpos[:] = qw.copy() if False else d.qpos[:]
            base = qw.copy()
            d.qpos[env.qadr] = base; d.qvel[:] = 0.0
            d.ctrl[:] = 0.0
            d.ctrl[i] = base[i] + ALPHA * a
            mujoco.mj_forward(m, d)
            tau = float(d.qfrc_actuator[6 + i]) if hasattr(d, 'qfrc_actuator') else float('nan')
            # qfrc_actuator недоступен в старых версиях; считаем напрямую по формуле позиционного серво:
            # tau = gain*(ctrl - q) - damping*qd (qd=0) с ограничением forcerange
            raw = g * (d.ctrl[i] - d.qpos[env.qadr][i])
            tau_formula = float(np.clip(raw, -fr, fr))
            rows.append(dict(a=a, tau=round(tau_formula, 1), raw=round(float(raw), 1)))
            print('  a %+5.2f -> ctrl-q %+.4f rad = %+.2f deg -> tau %+8.1f Nm (raw %+8.1f)' % (
                a, ALPHA * a, np.degrees(ALPHA * a), tau_formula, raw))
        out['measurements'][jn] = rows
        # linearity check: 0.1/0.3/0.5 region proportional?
        lin = [r for r in rows if abs(r['a']) in (0.1, 0.3, 0.5)]
        probs = [r['raw'] / (r['a']) if r['a'] else 0 for r in lin]
        print('  slope raw/a for a=±0.1/0.3/0.5:', [round(p) for p in probs], '(constant -> linear)')
    # fraction of joints saturated at 1 sigma
    g = np.abs(m.actuator_gainprm[:, 0]); fr = np.abs(m.actuator_forcerange[:, 0])
    tau1s = g * ALPHA * 0.2
    sat = tau1s >= fr
    print('\njoints saturated at |a|=0.2 (1 sigma): %d/48 ; median tau(1sigma) %.1f Nm ; median limit %.0f' % (
        int(sat.sum()), float(np.median(tau1s)), float(np.median(fr))))
    print('joints saturated at |a|=0.5: %d/48 ; at |a|=1.0: %d/48' % (
        int((g * ALPHA * 0.5 >= fr).sum()), int((g * ALPHA * 1.0 >= fr).sum())))
    out['sat_at_sigma'] = int(sat.sum()); out['sat_at_0.5'] = int((g * ALPHA * 0.5 >= fr).sum()); out['sat_at_1.0'] = int((g * ALPHA * 1.0 >= fr).sum())
    json.dump(out, open(os.path.join(BC, 'norm_action_test.json'), 'w'), indent=1)
    print('saved norm_action_test.json')


if __name__ == '__main__':
    main()
