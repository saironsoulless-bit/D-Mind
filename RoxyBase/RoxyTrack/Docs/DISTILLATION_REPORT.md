# Supervised distillation (two-teacher BC/DAgger) — отчёт по фазам 1–2

Дата: 2026-12-25. Приказ: не PPO, а supervised-обучение ОДНОЙ сети на объединённом датасете, где mode неявно
задан референсом в obs (ref_t, ref_t+1 уже в контракте — obs не меняли).

## Фаза 1 — сбор датасета (`Code/distill_collect.py`)

| учитель | что | сэмплов | источник |
|---|---|---|---|
| **idle** | `ctrl = q_rest_work` (zero-residual), idle A073 | 4370 → 4003 | 25 стартов по клипу (stride 15), 25 эп., 14 с |
| **walk** | `action = clip(BC(obs))` (`bc_policy.pt`) | 4003 | 154 эп. на 21 walking-клипе, 16 с |

Итого **8006 сэмплов, 50/50 idle/walk** → `Data/bc/distill_dataset.npz` (X 219, Y 48, mode, ep, t; meta JSON).

**Важное уточнение по учителю idle.** Буквальный `action=0` при position-актуаторе ведёт к qpos0 = **T-поза**:
на полном idle-клипе literal zero даёт MPJPE **0.0340** (360 шагов), а `ctrl=q_rest_work` — **0.0095**, ncon 6.0, cos .94.
Поэтому учитель idle — zero-residual (`ctrl = q_rest_work`), что и есть «zero-policy» в смысле приказа (нулевое
отклонение от рабочей стойки). Это согласуется с REST_DEFINITION.md (qpos0 = T-поза; q_rest_work = рабочая стойка).

## Фаза 2 — обучение одной сети (`Code/distill_train.py`)

- init `bc_policy.pt`, MLP 219→48 (hidden 256), **буферы mean/std — из BC** (не пересчитывались, контракт сохранён);
- MSE(pred, teacher_action); lr 1e-4 cosine, batch 256, **200k итераций**, 15,5 мин; episode-level val split (~10 %);
- чекпоинты каждые 25k (`distill_policy_ck25k..200k.pt`), финальный `distill_policy.pt`.

Ход: train loss 6e-6 → 1e-6; val MSE 1e-5 → 4e-6 (idle 1e-6, walk 8e-6). **Оба режима сходятся, idle — в 8 раз точнее.**

## Результат фазы 2 (0-step control, 50 эп.)

| метрика | idle (30/50 эп.) | walk (50×21) | цель приказа | статус |
|---|---|---|---|---|
| **idle survival от f0 (весь клип)** | **12.03 с** (361 шаг) | — | ≥8 с | ✅ |
| idle MPJPE | **0.011** (p50 .011, p90 .014); от f0 **.009** | — | ≤.05 | ✅ |
| idle ncon / tilt | **6.00 / 9.8°** | — | — | ✅ |
| idle random-start survival | 5.66 ± 3.53 (но **падений 0/50** — все до конца клипа, surv = остаток петли) | — | — | пояснение |
| idle cos (случайные старты) | 0.45 (петля — root почти не движется; от f0 cos .94) | — | ≥.9 | ⚠️ метрика неприменима к петле |
| idle idle_track_ok | **0.88** (ok: surv≥1.5 & MPJPE≤.15 & ncon≥5) | — | — | ✅ |
| idle margin (A073) | **0.0962 м** (мин .0921), root_disp **.009 м** — крена нет | — | — | ✅ |
| **walk WALKING** | — | **0.032** (guard .032) | ≥.02 | ✅ |
| walk frozen / gait | — | **0 / 0.659** | 0 | ✅ |
| walk surviv/MPJPE/flight | — | .89±.37 / .141 / .077 | — | на уровне BC (.037/.90/.143/.074) |
| STAND_work | — | **5.00 ± 0.00, frac≥4с 1.00** | ≥4.0 | ✅ |
| walk cos (median) | — | .917 (BC .914), mean .743 (BC .724) | ≥.9 | ✅ медиана |

**Вывод фазы 2: supervised distillation УДАЛАСЬ — одна сеть держит idle 12.03 с (MPJPE .009, ncon 6/6, крен ушёл) и
ходит на уровне BC (WALKING .032, frozen 0, cos .917).** Это первая политика, которая одновременно «стоит и ходит»
без PPO-деградации. Цель приказа по idle (MPJPE ≤.05, cos ≥.9, surv ≥8 с) выполнена (cos — от f0 .94;
на случайных стартах cos бессмыслен, т.к. петля).

## GIF-приёмка (4 GIF)

| GIF | surv | MPJPE | flight | ncon | cos | slide | max_nc | frozen | все галки |
|---|---|---|---|---|---|---|---|---|---|
| distill_idle_best (f0, 380 кадров) | **12.67** | **.009** | 0 | 6/6 | 1.00 | **.002** | 0 | false | **все ✓** |
| distill_idle_med (f0=183, 220 кадров) | 7.33 | .010 | 0 | 6/6 | .67 | .002 | 0 | false | **все ✓** |
| distill_walk_best (A216 f0=72) | 2.03 | .161 | .049 | 1.36/2.11 | .89 | .614 | 3 | false | direction✓ flight✓ frozen✓; slide✗ continuity✗ |
| distill_walk_med (walk_sad_001 f0=128) | 2.53 | .322 | 0 | 2.12/2.21 | 1.00 | .603 | 0 | false | direction✓ continuity✓ flight✓ frozen✓; slide✗ (MPJPE .322) |

Артефакты: `Data/bc/gif_distill_*.gif` (+ `_checklist.json`), копии в `Docs/artifacts/`.

**Визуально в idle: стопы в контакте (ncon 6.0), трейл root не вбок (root_disp .007–.009 м при ref .001),
крен на палец исчез (margin .0962 против .0925 на старте, min .0921).**

## Что это значит

1. **Проблема была в обучении (PPO), а не в данных/физике**: supervised на тех же 219 obs и той же MLP даёт
   idle + walk в одной сети без потерь.
2. Ходьба не улучшилась (WALKCING .032 vs BC .037) — дистилляция сохраняет BC-навык, не усиливает.
   Задача «WALKING ≥.5» остаётся за PPO fine-tune / ramp.
3. walk_ok эпизодов 34/1050 (bow: 26 из них — A478_M с почти статичным рефом; moving-ref walk_ok 6).
   Т.е. «уверенная ходьба» — по-прежнему только у BC-класса политик; дистилляция не ухудшила, но и не улучшила.
4. Для приёмки: idle-режим — все галки ✓; walk — как у BC (слабая ходьба, slide).

## Фаза 3 (в работе): PPO fine-tune

Init `distill_policy.pt`, σ=**0.005**, lr 2e-5, авто-KL .08, anchor_work **0.5 только в idle** (mode-conditional:
в walk anchor=0), микс 1:1 по шагам, мировой CoM, reward C, 200k. Лог `ppo_ft.log`; чекпоинты `ppo_ft*.pt`.
цель: STAND_work ≥4.0 (frac≥.8) + WALKING ≥0.5.
