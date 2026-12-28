# Приказ (14): recovery-ран — последняя непроверенная ручка

Дата: 2026-12-28 16:45. Код: `ppo_vel_shape.py` (`--soft_term`, `--push`, `--w_rec`, `--tilt_pen`, `--tilt_pen_w`).
Артефакты: `recovery_run.*`, `recovery_smoke_soft.*`, `recovery_smoke_push.*`.

## Контекст (не пересматриваем)

MVP зафиксирован: `distill_policy.pt` (idle 12.03 с), `gate_policy.pt` (.181), `pp o_vel_shape_2e_ck200k.pt` (3.77 с,
4 переступания, .78 м, slide .045). Архив 3a–3p — не трогать. Итог: стоит 12 с; переступает 4–5 раз на .8 м; ходьбы нет.
Почему не училась выправляться: терминация при tilt ≥25° обрывала эпизод до попытки; толчков не было; награда была
только за «не наклоняться».

## 1. Смягчённая терминация (`--soft_term 1`)

- **стало**: term = (h < 0.6) **или** (**tilt ≥ 35° И cmargin < −0.15**) **или** hard_phase_fail/statue_fail
  (в recovery-режиме hard_phase/statue выключены). При tilt 25–35° с CoM внутри/рядом опоры — **не обрываем**.
- `alive = 1` при tilt < 35 (в soft-режиме).
- **tilt-штраф**: `−2·max(0, tilt−20)` оставлен, но теперь регулируемый (`--tilt_pen`, `--tilt_pen_w`) — в ране 20 и 2.0,
  т.е. штраф за 25–35° не сильнее, чем «наклониться и выправиться» (r_up, alive остаются).
- **Проверка baseline на stage2e (без обучения)**: `recovery_smoke_soft` — **surv 4.13 с** (было 3.77), tilt_max 38.3°,
  slide .049, alt_filt 3, dist .77 → recovery-окно появилось.

## 2. Толчки (`--push 1`)

- Random impulse **5–15 Н·с** на торс: Δv = J/M, M = 96.74 кг; азимут равномерно 0..2π; момент случайный, **каждые 1–2 с**,
  **с первого шага** (не warmup). Лог: `push_log` — {t, amp, az, tilt_before, peak, tilt_after, recovered}.
- **Проверка на stage2e без обучения**: `recovery_smoke_push` — surv **3.30 с** (с толчками; без них 4.13),
  n_pushes 3, **recovery_rate 0.0**, push_peak 36.8° → толчок валит быстрее. Baseline зафиксирован.

## 3. r_recover (potential-based)

- `r_recover = w_rec · (tilt_prev − tilt_curr)/60` — награда за **уменьшение** наклона (градусы → шкала ~1),
  w_rec = **0.4** (`--w_rec`). Не зависит от абсолютного уровня → не меняет оптимум; стимулирует «выправиться» после пика.
- r_up .6, r_alive .5, r_vel 1.0 (target .3, vprog по yaw0), r_gait phase (L 0–.5, R .5–1, +1/−.5), r_lift 1.5/.05/σ.025,
  r_ds .4, r_shuf .25, **slide .8** (r_slide = −.8·max(0, slide_v−.2)), r_com onesided .5, root-progress .4,
  yaw-lock .6, yaw-rate .15, stall .25, tilt-term 25°, cap 15 с, σ .04, lr 5e-5, KL .08 — как в 3p.

## 4. Ран

- **init stage2e ck200k**, 800k, eval 50k (10 эп), eval пишет: surv, vfwd, root_disp, slide, alt_filtered, lift,
  tilt_mean, **tilt_max, recovery_rate, n_pushes, push_peak**, frozen, phase_corr, vprog.
- **Критерий 400k**: surv ≥6 с, disp ≥1 м, slide <.1, recovery ≥30%, tilt ≤35°.
- **Критерий 800k**: surv ≥10 с, disp ≥2 м, slide <.1, alt_filt ≥8, lift ≥.04, recovery ≥50%, tilt ≤15 в конце,
  frozen 0, **GIF с шагами**.
- Если 400k recovery rate ≥30%, но disp <1 м — тренд, продолжать до 800k.
- Если 400k recovery <10% — стоп, разбор (толчок слишком сильный? окно терминации короткое? r_recover не работает?).

**Это последняя непроверенная ручка. Не обещаю походки. Если не сработает — закрываем RL-этап.**
