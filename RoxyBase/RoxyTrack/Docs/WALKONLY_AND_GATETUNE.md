# Усиление ходьбы: walk-only PPO (σ=.025) и тюнинг velocity gate — отчёт

Дата: 2026-12-25 22:10. Приказ 12-25 21:10 (после distillation+gate как эталона).

## 0. Зафиксировано (commit + push)

- `distill_policy.pt` + velocity gate thr=.30 — **эталон «стоит и ходит»**, не трогали.
- В Docs зафиксировано: **PPO при σ=.005 арифметически невозможен** (KL≈(Δμ/σ)²/2; при σ=.005 сдвиг 0.003 рад → KL .18 > цели .08;
  факт из рана: KL .56–4.65 при цели .08, idle рухнул 12.03 с → 1.32 с);
  **velocity gate — decision-функционал, не политика, но даёт результат**.
- Локальные коммиты отправлены в GitHub (`origin/main` = 5f6b3daf → d079008e; 55+ коммитов ушли push'ем).

## 1. Walk-only PPO (`Code/ppo_walkonly.py`) — 200k, НЕ помог

Конфиг: init `distill_policy.pt`, микс **только 21 walk-клип** (idle 0 % в батчах, проверено логом), мировой CoM (support margin/0.0925),
reward C, w_prog .30, σ=**0.025**, lr 2e-5, авто-KL .08, anchor **0**, рефлексы 0.30×, толчки 6 Н·с p=0 (walk-only без толчков), 200k.

| шаг | WALKING | guard | gait | surv | MPJPE | flight | frozen | STAND_work | KL |
|---|---|---|---|---|---|---|---|---|---|
| 0 (distill) | .032 | .032 | .659 | .89±.37 | .141 | .077 | 0 | 5.00 | — |
| 100352 | .031 | .031 | .671 | .90±.38 | .141 | .080 | 0 | 1.83 | .05–.06 |
| 198656 | **.018** | .018 | .662 | .91±.37 | .142 | .087 | 0 | 1.63 | .066 (сред. послед. 20) |

- Displacement-only (19 клипов, 950 эп.): 100k walking **.023**, 200k **.020**, gait .676–.679, MPJPE .139–.140, flight .085–.093, frozen 0.
- Вклады walk (per-ep, 200k): alive +.079, pose +.437, contact +.074, com +.008, flight −.083, anchor 0, steps 21.9.
- **ВЫВОД: walk-only PPO при σ=.025 с distill-init НЕ усилил ходьбу** (WALKING .032→.018, ниже старта; порог ≥.5 не достигнут и близко).
  При этом idle/STAND_work не в миксе — но политика всё равно ушла от distill-оптимума (STAND_work 5.00→1.63 — вне микса, но дрейф).
  **Цель WALKING ≥.5 не достигнута.** Следующая ручка по приказу: curriculum по скорости (0.3–0.5 → 0.5–0.8), поднять вес com .10→.20.

## 2. Тюнинг velocity gate (`Code/gate_tune.py`) — лучший smoothstep thr=.40

`g = clip(|ref_v_xz|/thr,0,1)` (или smoothstep g²(3−2g)); `action = g·BC + (1−g)·q_rest_work`.
Скрининг 20 эп./клип + idle 30 (полные 50×21 — для топ-3):

| вариант | IDLE MPJPE | idle ok | WALKING | gait | frozen | STAND |
|---|---|---|---|---|---|---|
| linear .20 | .011 | .87 | .105 | .602 | 0 | 5.00 |
| linear .25 | .011 | .87 | .095 | .614 | 0 | 5.00 |
| linear .30 | .011 | .87 | .114 | .624 | 0 | 5.00 |
| linear .35 | .011 | .87 | .117 | .610 | 0 | 5.00 |
| linear .40 | .011 | .87 | .110 | .629 | 0 | 5.00 |
| linear .50 | .011 | .87 | .119 | .583 | 0 | 5.00 |
| **smooth .20** | .011 | .87 | .110 | .624 | 0 | 5.00 |
| **smooth .30** | .011 | .87 | .124 | .633 | 0 | 5.00 |
| **smooth .40** | .011 | .87 | **.129** | .619 | 0 | 5.00 |
| sqrt .30 | .010 | .87 | .081 | .600 | 0 | 5.00 |
| tanh .30 | .011 | .87 | .110 | .605 | 0 | 5.00 |
| distill linear .30/.40 | .011 | .87 | .114/.121 | .619/.621 | 0 | 5.00 |

**Полная валидация (50 эп.×21) топ-3:**

| вариант | WALKING | guard | gait | surv | MPJPE | flight | frozen | IDLE | STAND |
|---|---|---|---|---|---|---|---|---|---|
| **smooth .40** | **.120** | .095 | .624 | 1.10±.85 | .139 | .084 | 0 | .011/.88 | 5.00 |
| smooth .30 | .110 | .088 | .653 | 1.09±.82 | .139 | .084 | 0 | .011/.88 | 5.00 |
| linear .50 | .115 | .095 | .618 | 1.06±.78 | .142 | .086 | **1** | .012/.88 | 5.00 |

**Выбор: smoothstep thr=.40** (WALKING .120, frozen 0, gait .624, idle .011/ok .88). Валидация cos/progress:
cos mean **.736**, median **.917** (n=887); surv mean 1.31 с; progress ratio mean 1.30, median 1.26 (n=794) — политика идёт по референсу.
Displacement-only: walking **.104**, gait .612, surv 1.06, MPJPE .135, flight .087, frozen 0.
**ВЫВОД: gate tuning дал +12 % к WALKING (107→.120), не дотягивает до цели .15–.20; запасной вариант — smooth .40.**
Цель п.3 (WALKING .15–.20 без PPO) НЕ достигнута: ceiling gate ~.12 на 50×21.

## 3. Supervised distill на gate-роллаутах (`distill_collect_gate.py` → `distill_train.py`) — в работе

- учитель = gate policy (smooth .40): `action = g·BC + (1−g)·q_rest_work`;
- собрано 12006 сэмплов 50/50: idle 6003 (60 эп., старты по клипу), walk 6003 (213 эп.);
- обучение init `distill_policy.pt`, 200k, lr 1e-4 — `gate_policy.pt`, лог `gate_distill.log`;
- цель приказа: idle ≤.05 + WALKING ≥.10 (одна learned-политика, воспроизводящая gate).


## 4. Supervised distill на gate-роллаутах — УДАЛОСЬ (цель п.4 выполнена)

- Сбор `distill_collect_gate.py`: учитель = gate smoothstep .40; 12006 сэмплов 50/50 (idle 6003/60 эп., walk 6003/213 эп.) → `gate_dataset.npz`.
- Обучение `distill_train.py`: init `distill_policy.pt`, 200k, lr 1e-4, batch 256 → `gate_policy.pt`. val MSE 5.2e-4 (idle 1e-6, walk 9.3e-4 — учитель gate на walk «шумнее» BC).
- **Полная валидация 50×21 (`eval_gate_policy.py`, `gate_policy_eval.json`):**
  | метрика | значение | цель п.4 |
  |---|---|---|
  | idle MPJPE | **.012** (p50 .011), от f0 .010, ncon 6.0, tilt 9.85° | ≤.05 ✅ |
  | idle survival от f0 | **12.03 с** (361 шаг), ok .88; margin .0961 (мин .0924), root_disp .011 — крен ушёл | — ✅ |
  | **WALKING** | **.110** (guard .093) | ≥.10 ✅ |
  | gait / frozen | **.626 / 0** | ✅ |
  | surv / MPJPE / flight | 1.05±.75 / .138 / .081 | — |
  | **cos** | mean **.771**, median **.940** (n=876) | ≥.9 медиана ✅ |
  | STAND_work | **5.00 ± 0.00, frac≥4с 1.00** | ✅ |
  | DISP (19 клипов, 950 эп.) | walking **.098**, gait .620, surv 1.01, MPJPE .134, flight .083, frozen 0 | — |
- **Три сравнения (одна сеть, learned):** BC walk .037 → distill .032 → gate_policy **.110** (в 3× выше BC);
  учитель-gate .120 → студент .110 (воспроизвёл 92 %); idle .012 vs distill .011 — idle сохранён.
- **GIF (4):** gpol_idle_best 380 к. **12.67 с, .010, ncon 6/6, cos .92, slide .002 — все ✓**;
  gpol_idle_med 7.33 с .009 ncon 6/6 slide .001 ✓ (root_cos .08 — петля статична, направление не определено);
  gpol_walk_best A018 f1590 1.60 с .163 cos .98 slide 1.097 max_nc 3 flight .146 ✗; gpol_walk_med CMU 90_14 f174 1.93 с .277 cos 1.00 slide .223 max_nc 4.
- **ВЫВОД: п.4 ВЫПОЛНЕН — одна learned-политика (не decision-функционал) держит idle (.012, 12.03 с) и ходит WALKING .110 ≥.10.**
  Это потолок учителя-gate (.120); дальше — только усиление ходьбы (цель .5 не достигнута: .110 ≪ .5).

## Итог приказа 12-25 21:10 (п.1–4)

| пункт | результат | статус |
|---|---|---|
| 1. commit+push, формулировки в Docs | 55 коммитов в GitHub, формулировки зафиксированы | ✅ |
| 2. walk-only PPO (σ .025, мировой CoM, w_prog .30, anchor 0, distill init, 200k) | WALKING .032→.018 (не помог); STAND 5.00→1.63 | ❌ цель ≥.5 не достигнута |
| 3. gate tuning (.2/.4, плавность) | smoothstep .40: WALKING **.120** (50×21), .129 (скрин); цель .15–.20 не достигнута | ✅ частично |
| 4. distill на gate-роллаутах | `gate_policy.pt`: idle .012, **WALKING .110**, cos median .940, frozen 0, STAND 5.00 | ✅ цель (.05/.10) выполнена |
| 5. не трогать | idle-учитель, distill_policy, gate — не изменены; pose .65, obs, физика, flight .20, slide — не трогались | ✅ |

**Главный итог цикла:** одна learned-политика `gate_policy.pt` — «стоит (12.03 с, MPJPE .012) и ходит (WALKING .110, cos median .940)».
Осталась одна задача: усилить ходьбу с .110 до ≥.5 (curriculum по скоростям / вес com .10→.20 — по приказу).
