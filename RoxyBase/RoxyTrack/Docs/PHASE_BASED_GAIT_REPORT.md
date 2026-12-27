# Приказ (10): phase-based gait reward — расписание опоры по фазе T=1 с

Дата: 2026-12-28 02:10. Код: `ppo_vel_shape.py` (обновлён: `--gait_mode phase`, `--phase_T`, `--v_target`).
Артефакты: `ppo_vel_shape_3a.*`, `ppo_vel_shape_3a_smoke.*`.

## 1. Зафиксировано

- **stage2e ck200k = «первые шаги»** (3.77 с, 4 шага, .778 м, lift .045, gait 1.00) — эталон, не тронут.
- **В Docs**: «CoM margin сам по себе не даёт ходьбы — политика торгует штраф против скорости; нужна фазовая
  структура, не штрафы». (Подтверждено 4 ранами 2g–2j: exp-терм был мёртв → linear pen margin вырос −.09→−.05…−.06,
  но surv не вырос; curriculum r_vel .7 тоже не помог.)

## 2. Phase-based gait reward (реализовано)

- **Фаза как расписание в reward** (obs 219 НЕ менялся): `ph = (self.steps/30.0) % T / T`, **T = 1.0 с**
  (та же частота, что CPG 1.10 с).
- Расписание контактов: **фаза 0–0.5 → опора L (R поднята), 0.5–1 → опора R**.
- **`r_gait_schedule` (вес 1.0)**: `+1` если контакт совпадает с фазой (single-support L в 0–0.5 / R в 0.5–1),
  **`−0.5` при несовпадении** (включая both / none / противоположную опору). В `ppo_vel_shape.py`: `GAIT_MODE='phase'`,
  `PHASE_T`, `SCHED_MISMATCH=-0.5`; в `last` пишутся `phase`, `phase_L`, `r_gait_sched`, `phase_corr`.
- **Остальные термы оставлены**: r_foot_lift 1.5 / target .05 / σ .025; **r_vel 1.0, но target .3 (не .5)**;
  r_up .6; alive .5; r_ds .4; r_shuf .25; tilt-term 25°; **r_com_margin линейный .5** (`--com_mode pen`).
- **Кап 15 с (450 шагов)**: `stand_work_clip_15s.npz`, `--ep_cap 450`.
- **σ .04, lr 5e-5, KL .08, init stage2e ck200k, бюджет 800k**, eval каждые 50k (10 эп.), чекпоинты каждые 100k.
- Смоук: r_gait_sched .337 (частота совпадений), KL .755→.126, eval@2k surv 4.20, @4k surv 4.20, vfwd .122,
  gait_cycle 1.00, alt 4, lift .050.

## 3. Критерий «походка» (не изменился)

**surv ≥10 с (не падать до cap), ≥8 шагов (≥8 смен опоры), vfwd ≥.3, gait ≥.5, lift ≥.04, tilt ≤15°, frozen 0.**
Промежуточный (400k): surv ≥6 с, ≥6 шагов — тренд, продолжать.

Если phase-based ≥10 с → походка есть: GIF 10–15 с + плеер. Если ≥6 с но не 10 → curriculum «стоять дольше → медленный шаг»
(r_vel 1.0→.5→.3, hard terminate на margin < −.1) 400k. Если и 6 с нет (800k) → признать физический предел Roxy
(96.7 кг, CoM .85, стопа .39, hip 750) либо reference-based tracking с CPG-фазой.
