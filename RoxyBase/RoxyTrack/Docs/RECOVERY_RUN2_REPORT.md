# Приказ (15): последняя контрольная попытка recovery — исправленная механика (recov2)

Дата: 2026-12-28 17:40. Код: `ppo_vel_shape.py` (`--push_lo/--push_hi`, `--soft_tilt`, `--soft_marg`, `--tilt_pen_w`).

## Что исправлено (до рана)

| параметр | прошлый (recov1, 400k → 0%) | **сейчас (recov2)** |
|---|---|---|
| толчок | 5–15 Н·с | **2–5 Н·с** (Δv .02–.05 м/с) |
| терминация | tilt ≥35° И cmargin <−.15 | **tilt ≥45° И cmargin <−.20** (или h<.6) |
| r_recover | `.4·(prev−curr)/60` (штрафует рост) | **`.5·max(0, prev−curr)/60` — только награда за спад** |
| r_up | .6 | **.3** |
| tilt_pen | −2·(tilt−20) | **выключен** (`--tilt_pen_w 0`) |
| остальное | 3p | 3p: slide .8, root-progress .4, yaw-lock .6, yaw-rate .15, one-sided .5, phase, lift 1.5/.05, ds .4, alive .5, cap 15 с, σ .04, lr 5e-5, KL .08 |
| init | stage2e ck200k | **stage2e ck200k** |

## Смоук (1024 шага, init stage2e) — механика теперь работает

**surv 11.32 с** (было 3.77 при 25°; 4.13 при soft 35°), **recovery_rate 66.7%** (3 толчка: peak 17.5°),
tilt_max 38.2°, tilt_mean 12.2, slide .024, alt_filt 3, lift .048, root_disp .151.
→ порог 45° даёт окно на выправление; толчок 2–5 Н·с даёт пик ~15–25° (не выбрасывает за порог).

## Ран

- **recov2_run**: 400k от stage2e ck200k, eval 50k (10 эп), критерий 400k:
  **recovery ≥30%**, surv ≥4 с (не хуже baseline 3.30), disp ≥.8 м, slide <.1, alt_filt ≥3, tilt_max ≤45°; GIF best+med.
- push-лог: t, amp, tilt_before, peak, tilt_after, recovered.
- Если recovery ≥30% → тренд: продолжать 800k (цель ≥50%, surv ≥6 с), затем вернуть толчки 5–10 Н·с.
- Если recovery <10% и на этом (исправленном) тесте → **окончательно: «Roxy не выправляется не из-за механики, а из-за модели»** →
  закрываем RL-этап → анимационная ходьба + RL-баланс или переделка тела (решение инвестора).
