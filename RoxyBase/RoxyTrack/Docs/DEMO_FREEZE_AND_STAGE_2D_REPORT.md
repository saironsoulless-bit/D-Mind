# Приказ (8): stage2b зафиксирован как демо-эталон + демо-плеер + stage 2d

Дата: 2026-12-27 17:55. Код: `make_demo_showcase.py`, `demo_player_check.py`, `ppo_vel_shape.py` (stage2d: --w_lift 1.7
--lift_target .045 --lift_sigma .025 --w_shuf .25). Артефакты: `Player/demo_showcase.json`, `Player/demo_investor.html`,
`Player/DEMO_README.txt`, `Player/demo_shots/demo_*.png`, `ppo_vel_shape_2d*`, `eval_stage2d_*`.

## 1. Демо-эталон зафиксирован — stage2b

- Чекпоинт: `Data/bc/ppo_vel_shape_2b.pt`; GIF: `Data/bc/gif_stage2b_stand.gif`; eval: `Data/bc/eval_stage2b_stand.json`.
- **Демо-критерий выполнен**: **surv 3.73 с, vfwd .197 м/с, dist .74 м, gait 1.00, alt 3, lift .032, tilt 13.3°**;
  single-support 47/112 (L-only 26, R-only 21), both 65.
- Формальный «быстрый» критерий (.4 м/с, lift .05) — НЕТ: stage2c даёт .417 м/с / lift .040, но surv 1.97 с.
- torque — хуже (stage s45: .155 / lift .011 / gait 0 / both 110/112); масса 96.74 подтверждена (Unity inventory,
  21 кость; 105.36 = +8.62 jiggle).
- **eval на walk-клипах 0/25 — не показатель** (политика стартует со стойки, как в плеере).

## 2. Демо-плеер (собран, проверен)

- `Player/demo_showcase.json`: 2 эпизода — «MVP distill_policy — СТОИТ» (12.67 с, MPJPE .009, ncon 6/6) и
  «stage2b — ХОДИТ» (3.73 с, .197 м/с, .74 м, gait 1.00, alt 3, lift .032). Формат тот же (bones/order/episodes).
- `Player/roxy_player.html` — тот же плеер; HUD расширен: при наличии полей показывает **v, tilt, alt**.
  Открыть: `file:///.../Player/roxy_player.html?data=demo_showcase.json`.
- `Player/demo_investor.html` — страница для первого показа: две карточки с GIF (distill idle 12 с, stage2b 3.73 с),
  крупные числа, критерии, ссылка на плеер.
- `Player/DEMO_README.txt` — как открыть и что внутри.
- Проверено headless Edge (`demo_player_check.py`): 0 page errors, 2 эпизода, HUD idle→`t 2.03s MPJPE 0.011 ncon 6 h 0.863`;
  walk→`t 2.00s MPJPE 0.000 ncon 4 h 0.882 | v 0.139 м/с · tilt 14.7° · alt 3`. Скриншоты: `demo_shots/demo_idle_f60.png`,
  `demo_walk_f60.png`, `demo_investor_page.png`.

## 3. Stage 2d — дожать lift (init stage2b, 400k, r_vel 1.0, lift 1.7 / target .045 / σ .025, шарканье −.25)

| шаг | surv | vfwd | tilt | gait | alt | lift | dist |
|---|---|---|---|---|---|---|---|
| 51.2k | 3.23 | .187 | 12.2 | 1.00 | 4 | .036 | .63 |
| **100.4k** | **3.60** | .173 | 11.2 | 1.00 | 4 | **.041** | .62 |
| 151.6k | 3.80 | .173 | 11.4 | 1.00 | 4 | .045 | .64 |
| 200.7k | 2.43 | −.085 | 18.0 | 1.00 | 2 | .047 | .22 |
| 251.9k | **3.83** | .161 | 11.6 | 1.00 | 4 | .053 | .64 |
| 301.1k | 2.37 | .281 | 10.6 | 1.00 | 3 | .056 | .66 |
| 350.2k | 2.90 | .222 | 10.9 | 1.00 | 4 | .054 | .70 |
| 399.4k | 2.77 | .229 | 10.8 | 1.00 | 4 | **.057** | .68 |

**Оценка чекпоинтов на стойке (`eval_ckpt_stand.py`, `eval_shape_stand_gif.py`)**:

| ckpt | surv | vfwd | tilt | lift | alt | both |
|---|---|---|---|---|---|---|
| **2d_ck100k** | **3.70** | **.208** | 11.8 | **.041** | **4** | 55/111 |
| 2d_ck200k | 3.20 | −.267 | 23.5 | .047 | 2 | 49/96 |
| 2d_ck301k | 2.43 | .316 | 11.2 | .056 | 4 | 11/73 |
| 2d финал | 2.83 | .258 | 11.3 | .057 | 4 | 28/85 |

→ **stage2d ck100k — критерий 2d ВЫПОЛНЕН**: **lift .041 ≥.04 ✓, surv 3.70 ≥3 ✓, vfwd .208 ≥.20 ✓, gait 1.00 ≥.5 ✓**,
alt 4, dist .759 м, tilt 11.8, single-support 56/111 (L31/R25).
GIF: `gif_stage2d_ck100k_stand.gif`; eval: `eval_stage2d_ck100k_stand.json`.
Финал 2d (2.83/.258/.057) — быстрее и выше стопа, но <3 с (как и 301k); **лучший = ck100k**.

## 4. Итог для инвестора

- **«Roxy ходит в плеере» = достигнуто** (stage2b: 3.73 с, .74 м, 3 шага, gait 1.00, alt 3, lift .032).
- **stage2d ck100k — лучшее демо**: 3.70 с, .208 м/с, .759 м, **4 смены опоры, lift .041** (стопа выше, шаг явнее).
- Быстрая ходьба (.4 м/с, lift .05): 2d финал даёт .258/.057 (2.83 с), 301k .316/.056 (2.43 с) — скорость растёт
  ценой устойчивости (как 2c). Следующий шаг по приказу: r_vel 1.0→1.2 при контроле surv ≥3.
- Не трогали: MVP (distill 12.03 с, gate .181), obs 219, ретаргет, датасет, массу, CoM; torque не возвращали.
