"""shaping_math_check_2b.py — арифметика стадии 2b: lift .04+ должен давать больше, чем lift .02 при той же vfwd.

Параметры 2b: r_foot_lift вес 1.5, target .05, sigma .025 (резче); штраф за шарканье -0.25 если lift<.015 и vfwd>.05;
r_vel 1.0, r_up .6, r_gait .4 (непрерывный), r_ds .4, alive .5, tilt-term 25.
"""
import numpy as np

W_ALIVE, W_VEL, W_UP, W_GAIT, W_LIFT, W_DS, W_SHUF = 0.5, 1.0, 0.6, 0.4, 1.5, 0.4, 0.25
V = 0.5; LIFT_T, LIFT_S = 0.05, 0.025


def reward(vfwd, tilt, single, foot_h, both):
    alive = 1.0
    r_vel = float(np.clip(1.0 - abs(vfwd - V) / V, 0, 1))
    r_up = float(np.clip(1.0 - tilt / 60.0, 0, 1))
    r_gait = 1.0 if single else 0.0
    r_lift = float(np.exp(-((foot_h - LIFT_T) / LIFT_S) ** 2))
    r_ds = -(1.0 if (both and vfwd > 0.1) else 0.0)
    r_shuf = -(1.0 if (foot_h < 0.015 and vfwd > 0.05) else 0.0)
    tilt_pen = -2.0 * max(0.0, tilt - 20.0)
    return (W_ALIVE + W_VEL * r_vel + W_UP * r_up + W_GAIT * r_gait + W_LIFT * r_lift + W_DS * r_ds
            + W_SHUF * r_shuf + tilt_pen,
            dict(r_vel=r_vel, r_up=r_up, r_gait=r_gait, r_lift=r_lift, r_ds=r_ds, r_shuf=r_shuf))


def main():
    print('=== 2b параметры: W_LIFT %.2f target %.2f sigma %.2f ; W_SHUF %.2f (lift<.015 & vfwd>.05) ===' % (
        W_LIFT, LIFT_T, LIFT_S, W_SHUF))
    print('шаг 0.02 (шарканье, single-support, tilt 10):')
    a, da = reward(0.5, 10.0, True, 0.02, False)
    print('  total %.3f parts %s' % (a, {k: round(v, 2) for k, v in da.items()}))
    print('шаг 0.04 / 0.05 / 0.06 / 0.07 (single-support, tilt 10):')
    for h in (0.04, 0.05, 0.06, 0.07):
        b, db = reward(0.5, 10.0, True, h, False)
        print('  lift %.2f: total %.3f (r_lift %.2f)  delta vs 0.02: %+.3f' % (h, b, db['r_lift'], b - a))
    print('наклон (both, lift .003, tilt 10):')
    c, dc = reward(0.5, 10.0, False, 0.003, True)
    print('  total %.3f parts %s' % (c, {k: round(v, 2) for k, v in dc.items()}))
    print('наклон tilt 24.9: %.3f' % reward(0.5, 24.9, False, 0.003, True)[0])
    b5, _ = reward(0.5, 10.0, True, 0.05, False)
    print('\nшаг .05 (%.3f) vs наклон (%.3f): delta %+.3f' % (b5, c, b5 - c))
    b4, _ = reward(0.5, 10.0, True, 0.04, False)
    print('шаг .04 %.3f vs шаг .02 %.3f: delta %+.3f -> %s' % (b4, a, b4 - a, 'OK' if b4 > a else 'FAIL'))
    # also check lift .02 gets shuffle penalty (lift<.015? no) - it's .02 > .015 so no shuffle penalty
    a02sh, _ = reward(0.5, 10.0, True, 0.014, False)
    print('шарканье lift .014: total %.3f (штраф -%.2f)' % (a02sh, W_SHUF))


if __name__ == '__main__':
    main()

