# Приказ (7): стадия 2b (усиленный foot_lift) + torque + проверка массы

Дата: 2026-12-27 11:45. Код: `shaping_math_check_2b.py`, `ppo_vel_shape.py` (обновлён: --w_shuf, --lift_target,
--lift_sigma), `make_torque_sole_xml.py` → `roxy_track_v3_torque_sole.xml`, `ppo_torque_shape.py`, `torque_env.py`
(параметры torque_xml/gains_xml).
Артефакты: `ppo_vel_shape_2b.*`, `eval_stage2b_stand.json`, `eval_shape_2b.json`, `gif_stage2b_stand.gif`,
`shaping_math_check_2b.txt`, `ppo_torque_shape.*`.

## 3. Масса 96.7 — подтверждена (ошибки нет)

- MuJoCo-масса **96.74 кг** = сумма 21 основной кости `mesh_inertia_21.json`, исходник — Unity-inventory
  `Anatomy_RAN30/inventory.json` (162 строки, сумма **105.36 кг**; разница 8.62 кг — jiggle/аксессуары: Jaw .53,
  ShoulderPad .42×2, jiggle-части бёдер/колен .29 и т.п.).
- Unity-сцена задаёт `RoxyStage15.TotalMass = 105f` (`RagdollProfile.DefaultTotalMass = 105f`) — «90–120 кг, ориентир из ТЗ».
- **96.74 (21 кость) — корректная масса скелета**, это не ошибка; менять не стали (масса — анатомия).

## 1. Стадия 2b — усиленный foot_lift (init stage2, 400k, r_vel 1.0 НЕ трогали)

Параметры: **r_foot_lift вес 1.5** (было .6), **target .05** (было .07), **σ .025** (было .04);
**штраф за шарканье −.25** если lift<.015 и vfwd>.05; r_vel 1.0, r_up .6, r_gait .4, r_ds .4, tilt-term 25 — как было.

Арифметика (`shaping_math_check_2b.py`): шаг lift .04 = **3.678** vs шаг .02 = **2.755** (Δ +.923);
lift .05 = 3.900 (Δ +1.145); lift .06 = 3.678; lift .07 = 3.191; наклон = 1.394; tilt 24.9 → −8.555;
шарканье lift .014 = 2.339 (штраф −.25). → **шаг .04+ > шаг .02 ✓** (и > наклона).

| шаг | surv | vfwd | tilt | gait | alt | lift | dist |
|---|---|---|---|---|---|---|---|
| 51.2k | 3.57 | .164 | 9.6 | 1.00 | 3 | .022 | .58 |
| 100.4k | 3.70 | .165 | 10.9 | 1.00 | 3 | .025 | .61 |
| 151.6k | 3.57 | .155 | 12.0 | 1.00 | 2 | .024 | .57 |
| 200.7k | 4.97 | −.002 | 12.7 | 1.00 | 2 | .025 | .09 |
| 251.9k | 4.97 | −.001 | 12.7 | 1.00 | 3 | .026 | .09 |
| 301.1k | 3.10 | .199 | 10.5 | 1.00 | 3 | .028 | .60 |
| 350.2k | 2.10 | .296 | 11.4 | 1.00 | 3 | .032 | .61 |
| **399.4k** | **3.67** | **.173** | 12.9 | **1.00** | **3** | **.032** | .64 |

**Детально на стойке (`eval_stage2b_stand.json`)**: surv **3.73 с**, vfwd **.197 м/с**, dist **.74 м**, tilt 13.3°,
**foot_lift max .032 м** (mean .007), **alt 3**, single-support L-only 26 / R-only 21 / both 65 / none 0 (из 112).
→ **критерий 400k: lift ≥.04 — НЕТ (.032), vfwd ≥.20 — почти (.197), surv ≥3 — ДА (3.67–3.73), gait ≥.5 — ДА (1.00)**.
→ **демо-критерий приказа (surv ≥3, gait ≥.5, vfwd ≥.15, lift ≥.02) — ВЫПОЛНЕН**: 3.73 с, gait 1.00, .197 м/с, lift .032, alt 3, .74 м.
GIF: `gif_stage2b_stand.gif` (38 кадров), `gif_shape_2b_{best,med}.gif` (walk-клипы).
Eval 21 walk × 25: surv 1.34, vfwd −.173 → 0/25 — **не показатель** (политика обучена стартовать со стойки; в плеере старт со стойки).

**Сравнение stage2 → 2b**: lift .021→**.032**, alt 2→**3**, single-support 34→47 кадров; vfwd .163→.173;
surv 3.57→3.67. **Lift-ручка сработала.**

## 2. Torque-actuators + shaping (идёт)

- `make_torque_sole_xml.py` → `roxy_track_v3_torque_sole.xml` (48 motor, forcerange 750/450/250/60/350, как position).
- `ppo_torque_shape.py`: TorqueEnv(torque_xml=torque_sole, gains_xml=g1gain_sole) → PD-база gate_policy на каждом
  подшаге (128 подшагов, kp hip 8594 = порог 5°), action = residual moment/`max_tau` (a∈[-1,1]) → init a=0 == gate_policy;
  reward — stage2b shaping; σ=.04, lr 5e-5, 400k, clip=stand.
- Смоук: env корректен (torque_sole, kp 8594, max_tau 750); init стоит (surv 4.97, frozen 1.00).
- **Идёт** (медленно: 128 подшагов → ~63 с/rollout → ~3.4 ч). Срезы: 51k surv 4.97/vfwd .001/lift .001/gait 0 (стоит);
  22k-43k |a| .03, KL .01–.05. Цель: vfwd≥.25, lift≥.04, surv≥3.

## Что делать дальше (по результатам)

- **stage2b — лучший демо-результат**: 3.73 с, .197 м/с, gait 1.00, alt 3, lift .032, .74 м. Для плеера — годится.
- До «формального» критерия (.4 м/с, lift .05) не хватает; следующий шаг по приказу — не усиливать r_vel
  (stage 3 дал наклон), а **дожать lift до .04–.05** (ещё 1–2 итерации усиления lift / target .04),
  либо **r_vel 1.0→1.3** осторожно после lift ≥.04 (сейчас lift .032 — близко).
- Torque-ран ещё идёт; сравнить с stage2b по vfwd/lift/surv.
