# Сверка reward версии C + anchor 0.02 (блокер старта)

Дата: 2026-12-24. Тест: `Code/test_reward_c.py` — PASS.

## Требование ТЗ (версия C) vs код `reward_dm.py`

| терм | ТЗ C | код | статус |
|---|---|---|---|
| pose | 0.65 | W_POSE 0.65 | ✓ |
| vel | 0.10 | W_VEL 0.10 | ✓ |
| ee | 0.15 | W_EE 0.15 | ✓ |
| com | 0.10 | W_COM 0.10 | ✓ |
| root_pos | 0.15 | 0.15 (в total) | ✓ |
| root_vel | 0.15 | 0.15 (в total) | ✓ |
| contact | 0.25 | W_CONTACT 0.25 (σ_ncon 0.5) | ✓ |
| flight | −0.20 | W_FLIGHT 0.20 | ✓ |
| cp | 0.08 | W_CP 0.08 | ✓ |
| alive | 0.08 | W_ALIVE 0.08 | ✓ |
| tilt | 0.12 | W_TILT 0.12 | ✓ |
| foot | 0.05 | W_FOOT 0.05 | ✓ |
| jerk | 0.01 | W_JERK 0.01 | ✓ |
| anchor | 0.02 | в `ppo_ramp.Roll.step`, `w["anchor"]*mean(a²)` | ✓ |

## Найдено расхождение (исправлено)

`ppo_ramp.py`, ветка `fixed_weights` (используется прошлым адаптивным раном) задавала
`vel=0.15, com=0.15` вместо **0.10 / 0.10** (ТЗ C / `reward_dm.total()`).

Диф (исправлено commit-ом):
```diff
- roll.w = dict(pose=0.65, anchor=0.02, contact=0.25, flight=0.20, root=0.15, vel=0.15,
-               ee=0.15, com=0.15, cp=0.08)
+ roll.w = dict(pose=0.65, anchor=0.02, contact=0.25, flight=0.20, root=0.15, vel=0.10,
+               ee=0.15, com=0.10, cp=0.08)
```
После фикса: `test_reward_c.py` сверяет реальный выход `Roll.step` (фикс-веса C, adaptive=False) с
`RDM.total(c)` + anchor-член:
- `RDM.total(c) = 1.581645`
- `Roll.step rew = 1.578222`, anchor = `0.003423`
- `rew + anchor − total(c) = 2.22e-16` → **PASS**

## Как тест устроен (что именно проверено)

1. **Код-уровень**: все 13 весов `reward_dm` равны ТЗ C (таблица выше), допуск 1e-12.
2. **Реальный путь**: `ppo_ramp.Roll.step` с `adaptive=False`, `w = C fixed`, на кадре walk1:
   `rew + anchor == reward_dm.total(c)` — тождественно (2.2e-16).
3. `reward_dm.total(c, w_pose=None, w_contact=None, w_flight=None)` при дефолтах даёт ту же C.
4. `test_reward_dm.py` (30 проверок: ключи dict / формула / mutation / веса>0) — PASS.

## Правило для нового рана

Запуск только `--adaptive 0 --fixed_weights 1` (иначе в Roll.step включается адаптивный w_track по margin —
это уже проверенный тупик «замерзания»). Веса C фиксируются в `ppo_ramp.py` строго по таблице.
