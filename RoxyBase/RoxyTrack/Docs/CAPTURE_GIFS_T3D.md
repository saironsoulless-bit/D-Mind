# GIF'ы capture-серии (без толчка) + T3d

Дата: 2026-12-30. Код: `Code/make_capture_gifs.py` (честный REFERENCE = `env.ref_state(t)` стойки,
не копия политики; MPJPE = mean|policy−ref| по 21 телу; HUD: t, v(qvel z), tilt, ncon, alt(смены L/R)).

## GIF (Data/bc → Docs/artifacts)

| GIF | чекпоинт | факт |
|---|---|---|
| `gif_capture_t3c_ck51k_walk_attempt.gif` | ppo_capture_t3c_ck51k | **«идёт»**: 3 шага (alt 3) → наклон → падение 4.53 с, vfwd .143, honest .33 |
| `gif_capture_t3c_final_march.gif` | ppo_capture_t3c | **топтание/стойка 8 с**: alt 4 к 2.7 с, далее ncon 4, v≈0, z_end −.036, tilt 17.8 |
| `gif_capture_t3b_final_stand.gif` | ppo_capture_t3b | стойка 8 с, alt 3, v ≈ −.004 |
| `gif_capture_stage1_stand.gif` | ppo_capture_step | capture stage1: стойка 8 с, alt 2 |
| `gif_stage2e_walk_baseline.gif` | ppo_vel_shape_2e_ck200k | база: 3–4 шага + наклон, 3.8 с, .154 |
| `gif_distill_idle_stand.gif` | distill_policy | idle-стойка 8 с |

Ключевое из GIF: «идёт» — это всегда **3 шага и наклон**; «топтание» (T3c финал) — alt 4, но z_end −.036
(на месте), ncon 4; «стоит» (T3b финал) — alt 3, v≈0.
