# Supervised distillation (two-teacher BC/DAgger) + План Б (velocity gate) — ФИНАЛЬНЫЙ ОТЧЁТ

Дата: 2026-12-25. Приказ: supervised distillation одной сети вместо PPO. Фазы 1–2 выполнены; фаза 3 (PPO fine-tune) провалилась;
План Б (velocity gate) реализован и работает как decision-функционал.

## Фаза 1 — датасет (`distill_collect.py`)

| учитель | что | сэмплов | эп. |
|---|---|---|---|
| idle | `ctrl = q_rest_work` (zero-residual), idle A073 (362 к.) | 4370 → 4003 | 25 стартов (stride 15) |
| walk | `BC(obs)` из `bc_policy.pt`, 21 walking-клип | 4003 | 154 |
| **итого** | `distill_dataset.npz` (X 219, Y 48, mode, ep, t) | **8006, 50/50** | — |

Буквальный `action=0` = T-поза (qpos0): на idle MPJPE **.0340**; `ctrl=q_rest_work` — **.0095** (ncon 6.0, cos .94).
Учитель idle = zero-residual вокруг q_rest_work (это и есть «zero-policy» приказа). 

## Фаза 2 — supervised обучение (`distill_train.py`)

init `bc_policy.pt`; mean/std — буферы BC (не пересчитывались); MSE; lr 1e-4 cosine, batch 256, **200k** (15.5 мин);
episode-level val split; чекпоинты 25k..200k. val MSE 1e-5 → 4e-6 (idle 1e-6, walk 8e-6).

### Результат `distill_policy.pt` (0-step, 50 эп.)

| метрика | idle | walk (50×21) | цель | статус |
|---|---|---|---|---|
| survival от f0 | **12.03 с** (361 шаг) | — | ≥8 с | ✅ |
| MPJPE | **.011** (p50 .011, p90 .014; от f0 **.009**) | .141 | ≤.05 | ✅ |
| ncon / tilt | **6.00 / 9.8°** | — | — | ✅ |
| idle_track_ok | **.88** | — | — | ✅ |
| случайные старты | падений **0/50** (все до конца клипа; surv 5.66±3.53 = остаток петли) | — | — | пояснение |
| cos | от f0 **.94**; на случайных стартах .45 (петля — метрика неприменима) | median **.917** (BC .914) | ≥.9 | ✅ медиана |
| margin (A073) | **.0962** (мин .0921), root_disp .009 | — | — | крен ушёл |
| **WALKING** | — | **.032** (guard .032) | ≥.02 | ✅ |
| frozen / gait | — | **0 / .659** | 0 | ✅ |
| surv / flight | — | .89±.37 / .077 | — | на уровне BC (.037/.90/.143/.074) |
| STAND_work | — | **5.00±0.00, frac≥4с 1.00** | ≥4.0 | ✅ |

**Вывод: distillation УДАЛАСЬ** — одна сеть держит idle 12.03 с (MPJPE .009, ncon 6/6, крен ушёл) и ходит на уровне BC
(WALKING .032, frozen 0, cos median .917). Ходьбу не улучшила (BC-навык сохранён, не усилен).

### GIF (4 шт.)

| GIF | surv | MPJPE | flight | ncon | cos | slide | max_nc | галки |
|---|---|---|---|---|---|---|---|---|
| distill_idle_best (f0, 380 к.) | **12.67** | **.009** | 0 | 6/6 | 1.00 | **.002** | 0 | **все ✓** |
| distill_idle_med (f0=183, 220 к.) | 7.33 | .010 | 0 | 6/6 | .67 | .002 | 0 | **все ✓** |
| distill_walk_best (A216 f0=72) | 2.03 | .161 | .049 | 1.36/2.11 | .89 | .614 | 3 | direction✓ flight✓ frozen✓; slide✗ continuity✗ |
| distill_walk_med (walk_sad_001 f128) | 2.53 | .322 | 0 | 2.12/2.21 | 1.00 | .603 | 0 | direction✓ continuity✓ flight✓ frozen✓; slide✗ |

В idle: стопы в контакте (ncon 6.0), трейл root не вбок (.007–.009 м при ref .001), крен на палец исчез (margin .0962).

## Фаза 3 — PPO fine-tune — ПРОВАЛ (остановлен на 100k)

init `distill_policy.pt`, σ=.005, lr 2e-5, авто-KL .08, anchor_work .5 **только в idle** (mode-conditional; в walk anchor=0),
микс 1:1, мировой CoM, reward C, 200k. `ppo_ft.log`, `ppo_ft_ck100k.pt`.

На 100k: STAND_work **1.53** (было 5.00), IDLE **1.32±.32** MPJPE **.129** ok **.06** (было 12.03/.011/.88),
WALKING .025 (было .032), frozen 0, gait .669. **KL .56–4.65 при цели .08** — при σ=.005 KL-цель арифметически
недостижима (KL≈(Δμ/σ)²/2), early-stop рвёт минибатчи, политика дрейфует от distill-оптимума.
**ВЫВОД: PPO fine-tune от distill при σ=.005 не работает — «ещё 200k» не поможет. Остановлен.**

## План Б — velocity gate — РАБОТАЕТ (decision-функционал, не learned)

- `g = clip(|ref_root_vel_xz| / thr, 0, 1)`, ref-скорость = **obs[209:212]** (rv1, offset проверен);
  **`action = g·BC(obs) + (1−g)·q_rest_work`** (база — рабочая стойка, НЕ literal zero=T-поза).
- ref speed: idle mean .002 (p90 .004, max .006) → g≈0; walk mean .122 (p50 .112) → g→1.

| thr | IDLE MPJPE | IDLE ok | WALKING | frozen | STAND | gait |
|---|---|---|---|---|---|---|
| .05 | .011 | .88 | .043 | 0 | 5.00 | .675 |
| .10 | .011 | .88 | .065 | 0 | 5.00 | .660 |
| .15 | .011 | .88 | .073 | 0 | 5.00 | .658 |
| **.30** | **.011** | **.88** | **.107** | **0** | **5.00** | .650 |
| .50 | .012 | .88 | .115 | 1 | 5.00 | .618 |

**thr=.3:** WALKING **.107** (в 2.9× лучше BC .037), idle .011/ok .88, STAND 5.00 frac 1.00, frozen 0, gait .650.
Displacement-only (19 клипов, 950 эп.): walking **.096**, gait .640, surv 1.01, MPJPE .135, flight .082, frozen 0.
GIF (thr=.3): gate_idle_best 380 к. 12.67 с .009 ncon 6/6 cos .87 slide .001 — **все ✓**; gate_idle_med 7.33 с .009 ncon 6/6;
gate_walk_best A317 f53 1.63 с .152 cos .98 slide .438 max_nc 2; gate_walk_med A216 f82 1.53 с .102 cos .82 slide .581 max_nc 0.

**Честно:** gate — не выученная политика: один decision-функционал g(obs), stitching BC(walk) + q_rest_work(idle).
Цель «STAND_work ≥4.0 (frac≥.8) + WALKING ≥.5» НЕ достигнута (WALKING .107 ≪ .5); но «стоит и ходит» достигнуто
на уровне decision-функционала: STAND 5.00, idle 12.03 с, WALKING .107 — План Б из приказа.

## Три категории

- **работает:** supervised distillation (idle MPJPE .009/12.03 с/ncon 6; walk BC-level); velocity gate (WALKING .107, idle .011,
  STAND 5.00, frozen 0); мировой CoM-терм; GIF-приёмка.
- **не работает:** PPO fine-tune при σ=.005 (KL 1–4.6, idle рухнул); WALKING ≥.5 (даже gate .107).
- **не может работать в этой постановке:** PPO при σ=.005 (KL-цель недостижима, trust-region); «выученный» баланс+ходьба
  одной политикой — distillation сохраняет BC, но не усиливает ходьбу; нужен отдельный ramp/BC-усиление ходьбы.

## Артефакты (Docs/artifacts)

`distill_dataset.npz`, `distill_dataset_meta.json`, `distill_policy.pt` (+ ck200k), `distill_eval_0step.json`,
`distill_eval_walk.json`, `gif_distill_*` (4 GIF + чек-листы), `ppo_ft.log`, `ppo_ft_ck100k.pt`,
`velocity_gate_work_eval.json`, `velocity_gate_eval.json`, `gif_gate_*` (4 GIF + чек-листы).
Код: `distill_collect.py`, `distill_train.py`, `eval_distill.py`, `eval_distill_walk.py`, `world_com.py`,
экспортёр с `--gate_thr`.

## Фиксация формулировок (приказ 12-25 21:10)

- **PPO при σ=.005 арифметически невозможен**: KL ≈ (Δμ/σ)²/2; при σ=.005 даже сдвиг среднего на 0.003 рад даёт KL ≈ 0.18 > цели 0.08.
  В ране `ppo_ft` (фаза 3) фактический KL был 0.56–4.65 при цели 0.08 → early-stop рвал минибатчи, политика дрейфовала и idle рухнул
  (12.03 с → 1.32 с). Приказ: **не запускать PPO при σ<0.01; не «ещё 200k σ=.005»**.
- **Velocity gate — decision-функционал, не политика, но даёт результат**: `g=clip(|ref_v_xz|/thr,0,1)` из obs[209:212],
  `action = g·BC + (1−g)·q_rest_work`. Это не выученная сеть, а переключатель; эталон для сравнения (thr=.3):
  WALKING .107, idle .011 (ok .88), STAND_work 5.00 (frac 1.00), frozen 0.
- **Рабочая база «стоит и ходит» (не трогать)**: `distill_policy.pt` (idle 12.03 с, MPJPE .009, ncon 6/6) + velocity gate thr=.3
  (WALKING .107). Обе — эталон для следующих ранов.
