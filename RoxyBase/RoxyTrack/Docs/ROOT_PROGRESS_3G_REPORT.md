# Приказ (12): 3e — reward hacking; правило «GIF до PASS»; диагностика; root-progress + heading-lock (3g)

Дата: 2026-12-28 11:00. Код: `diag_3e_trajectory.py`, `reward_arith_3g.py`, `ppo_vel_shape.py`
(`--vel_prog`, `--w_prog`, `--w_lock`, `--w_yaw_rate`, `--w_stall`).
Артефакты: `diag_3e_trajectory.json`, `reward_arith_3g.json`, `ppo_vel_shape_3g.*`.

## 1. Зафиксировано

- **3e — регресс, не эталон. Reward hacking**: метрики выполнены (surv 15.0, alt 20, lift .106), но **root не
  перемещается по назначению — «статуя дёргается» / шагает по кругу**. Не походка.
- **Эталон «реального перемещения»**: **3d ck301k** (4.07 с, .49 м/с, alt 10, lift .174, dist 2.64 м, vprog .613)
  и **stage2e** (3.77 с, 4 шага, .78 м, lift .045). Не трогать.
- **Правило приёмки**: **GIF обязателен до выводов**; «походка» = **root_disp ≥ 2 м + vfwd ≥ .3 + визуально шаги**.
  Цифры без GIF — не PASS.

## 2. Диагностика 3e (`diag_3e_trajectory.py`)

| политика | surv | **root_disp** | path_len | vfwd_mean | **vprog_mean** (проекция на стартовый курс) | yaw range | alt | lift |
|---|---|---|---|---|---|---|---|---|
| **3e финал** | 15.0 | 3.421 | **6.01** | −.000 | **−.058** | **−177…+174°** (abs mean 66.7) | 20 | .106 |
| **3d ck301k** | 4.07 | 2.642 | 3.09 | **.492** | **+.613** | −40…+44° (abs 20.6) | 10 | .174 |
| 3d final | 9.07 | 2.909 | 4.67 | −.035 | +.285 | −174…+179° | 8 | .182 |
| 3f (heading .5) | 15.0 | 0.693 | 1.58 | .016 | +.014 | −176…+178° (abs 136) | 9 | .050 |

- 3e: root **ездит по кругу** (disp 3.42 м при path 6.01 м), yaw ±177°, vprog −.058 → **«топтание/круг»**.
- 3d ck301k: идёт **вдоль стартового курса** (vprog .613, yaw ±40°), disp 2.64 м за 4.07 с.
- **r_vel был проекцией на ТЕКУЩИЙ yaw** (`vfwd = v·[sin(yaw),cos(yaw)]`): при развороте vfwd→0, поэтому
  «шагать по кругу» даёт тот же r_vel, что «идти прямо» — **в этом корень** (подтверждено).
- **Почему 3d не удержал .49 до 10 с**: к 4.0–4.07 с tilt 23→27° и падение (термин tilt ≥25°); при этом
  yaw −38..−40° (уходит с курса), vprog 1.38–1.42. → ограничитель — tilt-терминация/наклон, не скорость сама.

## 3. Фикс reward (3g)

- **r_vel = проекция на НАЧАЛЬНЫЙ курс yaw0**: `vprog = vx·sin(yaw0)+vz·cos(yaw0)`; `r_vel = clip(1−|vprog−target|/target)`;
  `--vel_prog 1`, target .3. (В obs/phase не вмешивались; obs 219.)
- **r_root_progress** (potential): `clip((disp−disp_prev)/(0.5·dt), −1, 1)`, вес **.4** (`--w_prog`) — прямо за прирост
  root_disp вдоль heading.
- **yaw-lock**: `r_lock = exp(−(dyaw/0.3)²)`, вес **.6** (`--w_lock`).
- **yaw-rate штраф**: `−yaw_rate²·0.15` (`--w_yaw_rate 0.15`, qvel[4] вокруг up).
- **штраф за топтание**: `−1·0.25` если steps>60 и vprog<0.1 (`--w_stall 0.25`).
- Остальное НЕ трогали: one-sided r_com .5, lift 1.5/.05/σ.025, phase schedule, gait 1.0, up .6, alive .5, ds .4,
  shuf .25, tilt-term 25°, cap 15 с, σ .04, lr 3e-5, KL .08; init **3d ck301k**.

### Арифметика до PPO (`reward_arith_3g.py`, target .3, vel_prog, prog .4, lock .6, yaw_rate .15, stall .25)

| политика | surv | vprog | **rew** |
|---|---|---|---|
| 3e (крутится) | 14.97 | −.058 | **0.6043** (r_yaw_rate −.531, r_lock .083, r_stall −.139) |
| **3d ck301k (идёт)** | 4.07 | +.613 | **1.4933** (r_prog +.279, r_lock +.258) |
| 3d final | 9.07 | +.285 | 0.1867 (r_yaw_rate −1.155) |
| 3a (стояние) | 14.97 | −.002 | 1.0767 |
| stage2e | 3.80 | +.153 | 1.4181 |

→ **3e 0.604 < 3d ck301k 1.493** ✓; стояние 1.077 < 1.493 ✓; stage2e 1.418 < 1.493 ✓. «Крутить» стало невыгодно.

### 3g — запущен (400k, init 3d ck301k)
Смоук: eval@2k surv 3.57/vprog .158/alt 4/lift .192; eval@4k **surv 14.97, vprog .218, alt 38, dist 3.756, lock .127**;
KL .158→.074.
Критерий (жёсткий): **root_disp ≥2 м, vfwd_heading ≥.3, surv ≥10 с, alt ≥8, lift ≥.04, tilt ≤15, frozen 0**, GIF 10–15 с обязателен.
Промежуточный 400k: root_disp ≥1 м, vfwd_heading ≥.2.
Если 400k без ≥1 м → curriculum target .3→.25 + hard terminate margin<−.15 (400k), цель ≥10 с при vfwd ≥.2, disp ≥2 м.

## Приказ (12, доп.): свип «что делает шаг дешёвым» + жёсткая фаза (3h)

### Свип (3×200k от 3d ck301k; reward = 3g: vprog по yaw0 target .3, r_root_progress .4, yaw-lock .6,
### yaw-rate .15, stall .25, onesided r_com .5, lift 1.5/.05, phase, up .6, alive .5, ds .4)

- XML-варианты (`make_sweep_xmls.py`, только диагностика, канон не меняется):
  `roxy_track_v3_sweep_mass05.xml` — масса 96.74→**48.37 кг** (инерции ×0.5); `..._sweep_force2.xml` — forcerange
  hip 750→**1500** (knee 450→900, ankle 250→500); `..._sweep_gain10.xml` — kp ×.5 (5°→10°, kv ×√.5), как у G1.
- Обёртка `run_sweep.py <variant> ...args` (подменяет roxy_model.POS_XML после импорта).
- Запуски: `sweep_mass05.*`, `sweep_force2.*`, `sweep_gain10.*` (по 200k, init ck301k, eval 50k).
- Вопрос: какой рычаг даёт ≥10 с + root ≥2 м. Если масса ×.5 не помогает, а force ×2 помогает → «мышцы слабые».

### Жёсткая фазовая структура (3h)

- `--hard_phase 1`: **фаза L (0–.5) → контакт обязан быть L-only, иначе terminate**; фаза R → R-only. Не штраф, а
  terminate. Grace 0.5 с (15 шагов) — старт со стойки (both) допустим.
- `--hard_statue 1`: на 60-м шаге (2 с) если root_disp < 0.3 м → terminate («статуя»).
- Смоук 3h (init ck301k): eval@2k surv **1.00** — ck301k, обученный со штрафами, не проходит жёсткую фазу
  (phase_corr .47) → нужна адаптация с нуля.
- **3h запущен**: 400k от ck301k, полный 3g-reward + hard_phase + hard_statue, остальное то же.
