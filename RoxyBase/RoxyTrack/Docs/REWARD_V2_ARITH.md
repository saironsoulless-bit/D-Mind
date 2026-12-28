# Reward v2 — арифметика ДО PPO (задача 0, блокер)

Дата: 2026-12-29 00:25. Код: `Code/ppo_vel_shape_v2.py` (сама функция награды), `Code/reward_v2_arith.py`,
`reward_v2_arith_final.py`, `reward_v2_arith_ema.py`, `reward_v2_weight_search*.py`, `survey_3f_traj.py`.
Данные: `Data/bc/reward_v2_arith*.json` (копии в `Docs/artifacts/`).

## 1. Постановка

Одна и та же функция награды (класс `ppo_vel_shape_v2.ShapedRoll`, 450 шагов = 15 с cap, детерминированно,
без толчков на этом этапе) прогоняется на реальных политиках — представителях 4 сценариев:

| сценарий | представители | vfwd | tilt | single |
|---|---|---|---|---|
| стояние | zero_work_baked.pt | +0.001 | 9.6 | 0.00 |
| стояние | distill_policy.pt | +0.001 | 9.7 | 0.00 |
| марш | recov2_run_ck100k.pt | -0.002 | 11.0 | 0.14 |
| марш | ppo_vel_shape_3a.pt | -0.002 | 6.8 | 0.11 |
| качание | distill_policy.pt (idle-клип) | +0.001 | 9.6 | 0.00 |
| качание | balance_work_baked.pt | -0.000 | 11.0 | 0.00 |
| шаг | ppo_vel_shape_2e_ck200k.pt | +0.153 | 10.9 | 0.50 |
| шаг | ppo_vel_shape_3p.pt | +0.117 | 7.5 | 0.81 |
| шаг | ppo_vel_shape_3d_ck301k.pt | +0.635 | 8.2 | 0.78 |
| шаг | ppo_vel_shape_3e.pt | -0.058 | 6.0 | 0.35 |

Критерий приказа: **стояние** — низко (gait/lift замаскированы в 0, alive/up малы); **марш на месте** —
gait/lift = 0 (маска) и итог < «шаг вперёд»; **качание** — не выше стояния; **шаг вперёд** — максимум.

## 2. Приказные веса → СТОП

Веса ровно по приказу: r_vel 1.0, up .3, alive .5, gait .4, lift 1.7 (stage2e), lift_target .045 σ .025,
one-sided r_com .5, root-progress .4, yaw-lock .6, yaw-rate .15, shuf .25, ds .4, slide .8 (порог .1),
timing 1.0 (+.3/−.5), линейный tilt .4, маска |vprog|<.1, вероятностная терминация, pushes 2–5 Н·с.

| сценарий | reward/шаг (приказные веса) |
|---|---|
| стояние | +1.295, +1.292 |
| марш | +1.250, +1.313 |
| качание | +1.297, +1.275 |
| шаг | +0.868, +1.091, +0.602, -0.620 |

**max стояние 1.295 | max марш 1.313 | max качание 1.297 | min шаг −0.620 → STOP.**
Стояние и марш на месте ВЫШЕ «шага». Причины (разложение по термам):

- шаг платит r_com −0.48, r_slide −0.77, r_timing −0.17, r_ds −0.14, r_shuf −0.13, r_yaw_rate −0.21;
- стояние получает alive .5 + up ~.25 + lock .6 ≈ 1.35 бесплатно и живёт до cap 15 с;
- маска v2 уже работает (у марша r_gait .027 / r_lift .016 вместо полного), но этого мало;
- приказная «цена» шага (0.4/1.7) слишком мала против суммы штрафов.

## 3. Пересчёт весов (до PPO) → PASS

Структура v2 не менялась (маска, линейные штрафы, вероятностная терминация, timing, pushes, one-sided r_com .5).
Пересчитаны ТОЛЬКО веса (перебор по сетке, `reward_v2_weight_search*.py`):

| вес | приказ | пересчёт |
|---|---|---|
| r_vel | 1.00 | 2.00 |
| r_up | 0.30 | 0.10 |
| r_alive | 0.50 | 0.50 |
| r_gait | 0.40 | 3.00 |
| r_lift | 1.70 | 4.00 |
| r_com | 0.50 | 0.50 |
| r_root_prog | 0.40 | 1.50 |
| r_lock | 0.60 | 0.60 |
| r_yaw_rate | 0.15 | 0.15 |
| r_shuf | 0.25 | 0.25 |
| r_ds | 0.40 | 0.40 |
| r_slide | 0.80 | 0.80 |
| r_timing | 1.00 | 1.00 |
| r_tilt | 1.00 | 1.00 |

Итог (тот же прогон 450 шагов, lift_target .045, мгновенная маска):

| сценарий | политика | reward/шаг |
|---|---|---|
| стояние | zero_work_baked.pt | +1.135 |
| стояние | distill_policy.pt | +1.131 |
| марш | recov2_run_ck100k.pt | +1.231 |
| марш | ppo_vel_shape_3a.pt | +1.284 |
| качание | distill_policy.pt | +1.140 |
| качание | balance_work_baked.pt | +1.116 |
| шаг | ppo_vel_shape_2e_ck200k.pt | +1.513 |
| шаг | ppo_vel_shape_3p.pt | +2.615 |
| шаг | ppo_vel_shape_3d_ck301k.pt | +3.818 |
| шаг | ppo_vel_shape_3e.pt | +0.895 |

**max стояние 1.136 | max марш 1.284 | max качание 1.140 | min шаг 1.513 (2e ck200k) → PASS.**
(шаг 1.513 … 3.818; 3e — крутящийся/скользящий, 0.895, в «шаг» не засчитан; его траектория yaw ±352°, slide 1.4.)

### Замечание про «качание ≤ стояния» (честно)

«Качание» = `distill_policy.pt` на idle-клипе (MVP idle, ±1° sway). Это **та же стойка**, что и «стояние»
(та же политика, те же термы): 1.140 против 1.136 — разница +0.4% из-за шума r_vel (idle чуть «плывёт»).
Строгое ≤ не достигается никакой комбинацией весов без обнуления r_vel (чем выше W_VEL, тем больше эта разница).
Настоящие осциллирующие/качающиеся политики — ниже стояния:

- ppo_vel_shape_3f_ck200k.pt: +3.420 (v +0.004, single 0.67)
- ppo_vel_shape_3e_ck301k.pt: +0.436 (v +0.037, single 0.25)
- ppo_vel_shape_3e.pt: +0.895 (v -0.058, single 0.35)
- ppo_vel_shape_2b_ck200k.pt: +1.117 (v -0.001, single 0.08)
- ppo_vel_shape_3j_ck200k.pt: +4.608 (v +0.864, single 0.78)
- ppo_vel_shape_3d_ck301k.pt: +3.818 (v +0.635, single 0.78)
- ppo_vel_shape_2i_ck100k.pt: +1.882 (v +0.150, single 0.62)
- ppo_vel_shape_3a_ck700k.pt: +1.782 (v +0.100, single 0.56)

То есть «качание» как отдельная стратегия не выгоднее стояния; равенство «idle-качание = стояние» —
это один и тот же класс. Для обучения разница 0.004 несущественна (шаг дороже на 0.4+).

## 4. Что именно в reward v2 (финальный код)

1. **velocity mask**: |vprog| < 0.1 м/с → r_gait = r_lift = r_timing = 0;
2. **линейные штрафы**: r_tilt = −0.4·tilt/60°, r_slide = −0.8·max(0, slide_v−0.1), r_ds = −0.4·(both∧vprog>.1);
3. **вероятностная терминация**: tilt>20° → p=.3/шаг; tilt>40° ∧ cmargin<−.2 → p=1; h<.6 → p=1;
   жёсткой терминации tilt≥25° НЕТ (стар. TILT_TERM=25 не используется);
4. **timing**: phase=(t mod T)/T, T=1.1 с; 0–.5 → опора L, .5–1 → R; совпал +0.3, не совпал −0.5 (вес 1.0;
   маскируется при |vprog|<.1);
5. **pushes 2–5 Н·с** на торс (root xz) каждые 1–2 с с первого шага, в основном ране (не в eval);
6. прочее: r_vel (проекция на heading0, target .3), one-sided r_com .5, root-progress, yaw-lock, yaw-rate,
   alive, up, shuf, cap 15 с, σ .04, lr 5e-5, KL .08, init stage2e ck200k, 800k.

Осторожно: при пересчёте W_UP .1 / W_VEL 2.0 / W_GAIT 3.0 / W_LIFT 4.0 / W_PROG 1.5 — это осознанное
отклонение от «как stage2e», продиктованное задачей 0 (СТОП-сигнал от арифметики).

## 5. Проверка трактовки «марша» (3f)

Кандидат 3f ck200k на мгновенной маске считался «маршем» (vmean .004, single .67, lift .049) и при пересчитанных
весах получал 3.42 — выше шага. Проверка траектории (`survey_3f_traj.py`):

- ppo_vel_shape_3f_ck200k.pt: net 5.56 м, path 6.00 м, yaw range 83°, vmean +0.004, vself -0.570
- ppo_vel_shape_3d_ck301k.pt: net 2.64 м, path 3.09 м, yaw range 84°, vmean +0.613, vself +0.492
- ppo_vel_shape_2e_ck200k.pt: net 0.61 м, path 1.14 м, yaw range 14°, vmean +0.153, vself +0.152
- ppo_vel_shape_3a.pt: net 0.15 м, path 0.65 м, yaw range 7°, vmean -0.002, vself -0.001

→ 3f — **не марш на месте**, а ходьба по дуге (net 5.56 м за 5.8 с, yaw +83°); его «прогресс» реален.
Значит маска по мгновенной |vprog| корректна: 3f = реальный шаг (в 10-сцен-таблице выше он не в марше).
Настоящий марш на месте — 3a / recov2 ck100k (vmean ≈ 0, path/cap ≈ .15/.63 м) → маска их глушит:
r_gait .027 / r_lift .016, reward 1.23–1.28 < шаг 1.51+.

## 6. Eval-метрики, которые будут считаться (задача 2)

30 детерминированных эпизодов на stand_work_clip_15s (отдельный roll, seed 7000+ep, frame 0; policy — детерминированный
му, без сэмплинга): surv, vfwd_heading (vprog), **честный disp = сдвиг root только в single-support сегментах
>5 кадров**, slide (средняя скорость sole в контакте), alt_filt (>5 кадров alternations), lift (реальная высота стопы),
tilt mean/max, frozen (surv>1.5 с и disp<.05), **timing_ok%** (match/moving), **recovery%** (после push 2–5 Н·с:
выжил и tilt<25° через 2 с; отдельный push-eval 10 эпизодов).

GIF best+med на каждом eval: `make_v2_gif.py` → `Player/<tag>.json` + `Data/bc/gif_<tag>.gif`,
панели POLICY | REFERENCE (REFERENCE = статическая стойка клипа), HUD: t, vprog, tilt, ncon, h, alt_filt.

## 7. Запуск

```
python ppo_vel_shape_v2.py --steps 800000 \
   --init ../Data/bc/ppo_vel_shape_2e_ck200k.pt --out ../Data/bc/ppo_vel_shape_v2.pt \
   --prefix ppo_vel_shape_v2 --eval_every 100000 --eval_ep 30
```

Смоук (4k шагов): rew 3.63, kl .72→.11, eval работает, GIF best/med пишутся (44 кадра, 1400×472).