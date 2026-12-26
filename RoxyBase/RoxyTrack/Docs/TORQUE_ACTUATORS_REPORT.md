# Torque-actuators в нашем MuJoCo: 400k pure-velocity — НЕ дал роста (окончательный аргумент за промышленный стек)

Дата: 2026-12-26 19:50. Код: `make_torque_xml.py`, `roxy_track_v3_torque.xml`, `torque_env.py`,
`ppo_torque_vel.py`, `eval_torque_vel.py`, `eval_torque_baseline.py`.
Артефакты: `ppo_torque_vel.log`, `ppo_torque_vel_slices.json`, `ppo_torque_vel_log.json`,
`eval_torque_final.json`, `eval_torque_200k.json`, `gif_torque_final_{best,med}.gif`.

## Что сделано

1. **XML**: `roxy_track_v3_pos.xml` → `roxy_track_v3_torque.xml`. 48 `<position>` заменены на 48 `<motor>` с теми же
   forcerange (hip 750, knee 450, ankle 250, toe 60, torso 350 Нм), gear=1, ctrlrange=±forcrange.
   Масса, геометрия, подошвы, контакты — **не менялись**.
2. **Среда** `TorqueEnv`: ctrl=момент (Нм); `step_tau(tau, target)` на каждом подшаге:
   `τ = clip(tau_res + kp·(target−q) − kv·qd, ±max_tau)`. kp/kv — из старого position-XML.
   Эквивалентность старому серво: при **128 подшагах** (dt 0.26 мс) PD к целям gate на stand_work даёт
   **surv 5.00 с, h .863** — как position-env; при 16/32/64 подшагах явная PD неустойчива (1.3–1.7 с).
3. **PPO** `ppo_torque_vel.py`: action a∈[-1,1]^48 → τ_res = a·max_tau; init residual=0 → **старт = gate_policy**
   через PD-базу (obs 219, reward как pure-velocity: r_vel 1.0 к .5, r_up .3, alive .5, gait .3);
   σ=0.2, lr 5e-5 (адаптивный), KL .08, 400k, 128 подшагов.
4. Смоук: 2048 шагов, KL .0008, init eval surv 1.00 (walk) — старт как gate.

## Результат 400k

| шаг | 51k | 100k | 152k | 201k | 252k | 301k | 350k | 399k |
|---|---|---|---|---|---|---|---|---|
| surv, с | 1.35 | .84 | 1.33 | **1.38** | 1.03 | .89 | 1.05 | 1.12 |
| vfwd | −.356 | .142 | .207 | −.201 | −.143 | .262 | −.209 | .100 |
| tilt | 16.0 | 13.8 | 17.7 | 18.2 | 17.0 | 22.0 | 14.4 | 17.3 |
| gait_cycle frac | .40 | .60 | .60 | .80 | .80 | .70 | .60 | .70 |

- KL: median **.053**, но скачки до 30.6 (it 120–125, 247k–258k), lr упал до пола 1e-7; lr range 1e-7..5e-4.
- **|μ| = 0.00–0.09 в единицах max_tau** → residual ≈ 0–68 Нм (hip), т.е. политика почти не сдвинулась от PD-базы.
- **Финальная оценка 21 клип**: surv **1.14 с**, vfwd **−.171**, tilt 18.8°, gait_cycle frac .86, dist .59 → **0/21**
  полного критерия; >2 с — **1/21** (лучший эпизод 2.63 с, vfwd .675).
- 200k-срез: те же числа (surv 1.14, vfwd −.170) — веса различаются (diff .0049), поведение — нет.

## Контроль: baseline (residual = 0, чистый PD к gate_policy)

`eval_torque_baseline.py`, 21 клип: surv **1.26 с**, vfwd −.180, gait frac .81, >2 с — 2/21.
→ **PPO с torque не улучшил baseline** (1.14 vs 1.26, в пределах шума; финал хуже на .12 с).

## Вывод (по приказу, п.3)

**Torque в нашем MuJoCo не дал роста за 400k (surv 1.14 vs baseline 1.26, критерий >2 с — 1/21).**
Это **окончательный аргумент за промышленный стек** (пилот п.2 — основной). Т.е. дело не только в позиционном
серво: с линейным torque-управлением и стабильным стартом от gate PPO тоже не учится ходить за 400k.
Согласуется с выводами: физика достаточна по RMS, но пики 2087 Нм, подошвы 6 капсул, CoM .833 — возможно,
нужна переделка модели/ретаргета, а не «ещё раны».

## План (по приказу)

- **Пилот Isaac Lab / MuJoCo Playground** — на этом железе НЕ запускается: Python 3.14, torch CPU, CUDA недоступна,
  GPU GTX 1060 3GB, WSL отсутствует. Нужен Linux/WSL2 + RTX (или облачная GPU). См. `PILOT_AND_TORQUE_PLAN.md`.
  Пилот: один walk-клип, DeepMimic-reward, PPO 1–2M → критерий survival ≥3–5 с, MPJPE ≤.15.
- Если оба (torque + пилот) не дают → разбор Roxy-модели: масса, актуаторы, CoM, подошвы, ретаргет — отдельный этап.

## Не тронуто
distill (12.03 с), gate_policy (.110), BC (1.60 с), pose .65, flight .20, obs 219, slide, рефлексы .30×;
position-XML и все прежние чекпоинты не изменялись (torque — отдельный XML/среда).
