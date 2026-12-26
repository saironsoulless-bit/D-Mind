"""shaping_math_check.py — приказ (6) задача 1: численная проверка «наклон < шаг» по reward (до PPO).

Считаем суммарный reward для двух сценариев при vfwd=.5:
  A. НАКЛОН: обе стопы в контакте, подъём стопы ~0, tilt 10° (как у вырожденного оптимума)
  B. ШАГ: одна стопа оторвана (~7 см), single-support, tilt 8°
Формула:
  rew = 0.5·alive + 1.0·r_vel + 0.6·r_up + 0.4·r_gait + 0.6·r_foot_lift + 0.4·r_ds + tilt_pen
  r_vel = clip(1-|v-0.5|/0.5,0,1)  (при .5 → 1.0 обоим)
  r_up  = clip(1-tilt/60,0,1)
  r_gait= 1 single-support иначе 0
  r_foot_lift = exp(-((foot_h-.07)/.04)²), foot_h=max по стопам
  r_ds = -1 если both contact и vfwd>.1
  tilt_pen = -2·max(0, tilt-20°)
"""
import numpy as np

W_ALIVE, W_VEL, W_UP, W_GAIT, W_LIFT, W_DS = 0.5, 1.0, 0.6, 0.4, 0.6, 0.4
V = 0.5; LIFT_T, LIFT_S = 0.07, 0.04


def reward(vfwd, tilt, single, foot_h, both):
    alive = 1.0
    r_vel = float(np.clip(1.0 - abs(vfwd - V) / V, 0, 1))
    r_up = float(np.clip(1.0 - tilt / 60.0, 0, 1))
    r_gait = 1.0 if single else 0.0
    r_lift = float(np.exp(-((foot_h - LIFT_T) / LIFT_S) ** 2))
    r_ds = -(1.0 if (both and vfwd > 0.1) else 0.0)
    tilt_pen = -2.0 * max(0.0, tilt - 20.0)
    return (W_ALIVE + W_VEL * r_vel + W_UP * r_up + W_GAIT * r_gait + W_LIFT * r_lift + W_DS * r_ds + tilt_pen,
            dict(r_vel=r_vel, r_up=r_up, r_gait=r_gait, r_lift=r_lift, r_ds=r_ds))


def main():
    print('=== A. НАКЛОН (обе стопы в контакте, подъём ~0, tilt 10°, vfwd .5) ===')
    a, da = reward(0.5, 10.0, single=False, foot_h=0.003, both=True)
    print('  total %.3f  parts %s' % (a, {k: round(v, 2) for k, v in da.items()}))
    print('=== B. ШАГ (стопа оторвана 7 см, single-support, tilt 8°, vfwd .5) ===')
    for tilt in (8.0, 10.0, 12.0):
        b, db = reward(0.5, tilt, single=True, foot_h=0.07, both=False)
        print('  tilt %.0f: total %.3f  parts %s' % (tilt, b, {k: round(v, 2) for k, v in db.items()}))
    b, db = reward(0.5, 8.0, single=True, foot_h=0.07, both=False)
    print('\nDELTA (шаг 7см/tilt8° - наклон/tilt10°): %.3f' % (b - a))
    print('  из чего: gait %.2f + lift %.2f + ds %.2f + up(+-) %.2f' % (
        W_GAIT * (db['r_gait'] - da['r_gait']), W_LIFT * (db['r_lift'] - da['r_lift']),
        W_DS * (db['r_ds'] - da['r_ds']), W_UP * (db['r_up'] - da['r_up'])))
    # what if lean gives higher r_vel (say .6 vs .5)?  reward r_vel both ~1.0; lean at .6: |.6-.5|/.5=.2 -> .8
    a2, _ = reward(0.6, 10.0, single=False, foot_h=0.003, both=True)
    print('\nНАКЛОН при vfwd .6 (r_vel .8): total %.3f -> шаг всё равно %s' % (a2, 'ВЫШЕ' if b > a2 else 'НИЖЕ'))
    print('НАКЛОН при tilt 15°: total %.3f' % reward(0.5, 15.0, False, 0.003, True)[0])
    print('НАКЛОН при tilt 20°: total %.3f' % reward(0.5, 20.0, False, 0.003, True)[0])
    print('НАКЛОН при tilt 24.9°: total %.3f' % reward(0.5, 24.9, False, 0.003, True)[0])
    print('ШАГ при foot_h .03: total %.3f' % reward(0.5, 8.0, True, 0.03, False)[0])
    print('ШАГ при foot_h .05: total %.3f' % reward(0.5, 8.0, True, 0.05, False)[0])
    # step but both feet still on ground (no clearance): single support False -> gait 0
    print('попытка «шаг» без отрыва (both, foot_h .003): total %.3f' % reward(0.5, 10.0, False, 0.003, True)[0])


if __name__ == '__main__':
    main()

