# Приказ (13): slide — обязательный критерий; 3j — sliding statue; foot-slip penalty (3m)

Дата: 2026-12-28 13:50. Код: `diag_slide.py`, `reward_arith_slide.py`, `ppo_vel_shape.py`
(`--w_slide`, `--slide_vth`, `--slide_term`, фильтр alt `ALT_MIN_FRAMES=5`, `slide_mean`/`alt_filt_mean` в eval).
Артефакты: `diag_slide.json`, `reward_arith_slide.json`, `ppo_vel_shape_3m.*`.

## 1. Зафиксировано

- **3j — НЕ эталон. Sliding statue**: root едет 3.55 м, но **стопы скользят, шагов визуально нет**; alt/lift —
  артефакты contact-детектора при слайде.
- **Slide — обязательный критерий PASS** (наряду с GIF): **slide_mean < 0.1 м/с при контакте**. Без него числа не принимаются.
- Эталоны к перепроверке: **3d ck301k** (2.64 м, но был slide .42–.89 — не идеал) и **stage2e** (4 шага, .78 м) —
  slide перепроверен (см. ниже).

## 2. Диагностика slide (`diag_slide.py`)

Slide = скорость центров подошвенных капсул в xz (м/с) для стопы В КОНТАКТЕ (y<0.005); mean/max по кадрам;
alt = смены single-support; alt_filtered = только сегменты single-support длиной > 5 кадров.

| политика | surv | disp | **slide_mean** | slide_max | slide frac >0.3 | lift_max | alt_naive | **alt_filtered** |
|---|---|---|---|---|---|---|---|---|
| **3j final** | 4.40 | 3.551 | **0.95** | 3.79 | .74 | .186 | 12 | **2** |
| 3j ck200k | 4.00 | 3.540 | 0.874 | 3.24 | .70 | .090 | 10 | 2 |
| 3j ck301k | 13.10 | 2.886 | 1.135 | 3.72 | .91 | .043 | 21 | 3 |
| 3d ck301k | 4.07 | 2.642 | **1.015** | 3.33 | .75 | .174 | 10 | 2 |
| 3g ck301k | 2.67 | 1.456 | 0.956 | 3.15 | .83 | .113 | 3 | 2 |
| 3e final | 15.0 | 3.421 | 1.33 | 4.70 | .97 | .106 | 20 | 5 |
| **stage2e ck200k** | 3.80 | .612 | **0.045** | .345 | .01 | .045 | 4 | **3** |

**Подтверждено**: у 3j slide 0.95 м/с (max 3.79) — «стопы скользят». **alt 12 → alt_filtered 2** — почти все смены опоры
короче 5 кадров (flicker при скольжении). **stage2e — slide 0.045 (настоящие шаги)**, alt 4 → filtered 3.
→ единственный честный «шаг» эталон — stage2e; 3j/3d/3e — слайд.

- **lift**: `_sole_heights` = y центра капсулы − (|R[1,2]|·half_len + radius) — реальная нижняя точка капсулы;
  lift .186 у 3j — это max по кадрам, но **mean .03**: стопа в основном на земле, а «высокие» кадры — при скольжении.
  Знак/смещение не артефакт, но lift сам по себе при слайде не показателен.
- **alt**: наивный счётчик считал каждую смену single-support (включая flicker) → переоценка (12 vs 2).
  Исправлено: `ALT_MIN_FRAMES=5` — считаем только сегменты single-support длиной > 5 кадров.
- **Slide НЕ в reward** (grep: `slide|foot_vel|slip` — пусто до патча). Подтверждено.

## 3. Фикс (3m)

- `--w_slide 0.8`: `r_slide = −w·max(0, slide_v − 0.2)` где slide_v = max скорость sole-геом в xz среди стоп в контакте.
  Опция `--slide_term` (hard foot-lock: terminate если slide_v > порог).
- Сохранено: one-sided r_com .5, root-progress .4, yaw-lock .6, yaw-rate .15, stall .25, phase schedule (gait 1.0),
  lift 1.5/.05/σ.025, up .6, alive .5, ds .4, tilt-term 25°, cap 15 с, σ .04.
- Eval теперь пишет `slide_mean`, `slide_max`, `alt_filt_mean` в каждый срез.
- **Арифметика до PPO** (`reward_arith_slide.py`, w_slide .8):
  stage2e **1.4193** (slide .046) > стояние 3a 1.0760 (slide .009) > 3d ck301k .8329 > **3j .5840** (r_slide −.658);
  3j ck301k −.6624 (r_slide −.894). → **слайд стал невыгоден**, stage2e — лучший по reward.
- Смоук (init 3j): eval@2k surv 5.83, vfwd .592, disp 7.03, alt 9, lift .079 — старт хороший (slide 1.40 на 1 итерации).
- **3m запущен**: 400k от 3j, w_slide .8, eval 50k.
- Критерий: root_disp ≥2 м, vfwd_heading ≥.3, surv ≥10 с, alt ≥8 (filtered), lift ≥.04, **slide_mean < .1**,
  tilt ≤15, frozen 0, GIF. Промежуточный 400k: disp ≥1 м, slide < .2, alt ≥6.

## ВАЖНО: 3m НЕДЕЙСТВИТЕЛЕН — баг: slide-штраф не применялся

- После запуска 3m выяснилось: `W_SLIDE`, `SLIDE_VTH`, `SLIDE_TERM` были в `global`, но **присваивания из args
  в main не было** (замена в скрипте не совпала по отступам) → **3m шёл с W_SLIDE=0.0** (заголовок лога без w_slide).
  Результаты 3m (surv 10–14, slide 1.2–1.8) — это **старый 3j-reward без слайд-штрафа**, не считать.
- Исправлено: добавлено `W_SLIDE = args.w_slide; SLIDE_VTH = args.slide_vth; SLIDE_TERM = None if ...` + вывод
  `w_slide`/`slide_term` в заголовок. Смоук подтвердил: `w_slide 0.80`, r_slide −.758 (slide_v .931), rew упал.
- **Второй баг**: фильтр alt (`ALT_MIN_FRAMES`) не считал смены, т.к. сегменты закрываются кадром «both» ('.') —
  логика закрытия не учитывала. Исправлено (`_fix_altfilt2.py`): 3j n_alt 12 → **n_alt_filt 2** (совпадает с diag_slide).
- **3o запущен** (400k, init 3j, W_SLIDE .8 РЕАЛЬНО активен, alt-фильтр исправлен, eval 50k).
