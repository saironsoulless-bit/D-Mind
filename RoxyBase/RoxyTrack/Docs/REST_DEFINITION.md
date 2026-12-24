# Определение rest и рабочей стойки (REST_DEFINITION.md)

Дата: 2026-12-24. Блокер старта рана `ppo_work`.

## Что было не так (признано)

- `qpos0` (bind-rest, все hinge = 0) — **T-поза**: руки разведены (Right_Arm_X 1.67, Left_Arm_X 1.54, Elbow 0.98 рад от
  шаговой стойки), стопы вместе.
- `stand_clip.npz` — это **кадр 0 walk1** (руки внизу, шаговая стойка, |L−R| стоп = 0.22 м), НЕ rest-поза.
- `ctrl=0` у position-актуатора ведёт q → qpos0 → **«STAND 5.00 с» = удержание T-позы**, а не рабочей стойки.
- anchor(b) с rest=qpos0 тянул политику к T-позе → STAND не рос, WALKING упал (.037→.017).
- Все прошлые «STAND ≥4» — артефакт T-позы; как сравнение невалидны (пометить в сводках).

## Определения

| термин | значение |
|---|---|
| **qpos0** | bind-rest модели, hinge=0 → **T-поза** (руки в стороны). Только для сравнения, не для anchor/STAND. |
| **q_rest_work** | рабочая стойка: **один реальный кадр** датасета — `SomaUniform/221125/neutral_idle_loop_001/A073`, **frame 0** (не усреднение). Файл: `Data/bc/q_rest_work.npy` (48 углов, qpos[env.qadr]). |
| **stand_work_clip.npz** | тот же кадр A073 f0, повторённый 150 раз (для eval STAND_work), `Data/bc/stand_work_clip.npz`. |

## Валидация q_rest_work (до старта)

| проверка | значение |
|---|---|
| PD hold: ctrl = q_rest_work (рефлексы 0.30×, 5 с cap) | **5.00 с** (честный PD-бейзлайн) |
| h / ncon / margin CoM | 0.865 м / **6 из 6 капсул** / **+0.040 м** (CoM внутри опоры) |
| ширина стойки (L−R стопы) | **0.21 м** (у walk1 f0 0.22 м; у T-позы шире) |
| отклонение от qpos0 по группам | руки **0.11**, ноги 0.10, торс 0.04 рад |
| BC+DAgger на stand_work | **1.77 ± 0.00 с** (падение; deviation от q_work 0.0001 — сидит на позе, но тонет) |
| zero-action на stand_work | 5.00 с (держится qpos0=T-позу) |

Поза в плеере: `Data/bc/rest_work_preview.png` (POLICY | REFERENCE, idle-стойка, руки внизу, стопы под тазом),
данные `Player/rest_work.json`. **Требует приёмки глазами директора** — если поза не выглядит естественной, кадр пересмотреть.

## Какие кадры рассматривались (SomaUniform idle, PD-hold при ctrl=q)

| клип | ширина | arm_dev | margin | PD-hold |
|---|---|---|---|---|
| **neutral_idle_loop_001/A073 f0** | **0.21** | 0.11 | +0.040 | 5.00 с |
| neutral_idle_loop A079 f0 | 0.19 | 0.22 | +0.043 | 5.00 с |
| Idle_Right_001/A018 f0 | 0.26 | 0.10 | +0.034 | 5.00 с |
| Idle_Right_001/A017 f0 | 0.35 | 0.13 | +0.061 | 5.00 с |
| Idle_Right_001/A019 f0 | 0.25 | 0.09 | +0.024 | 5.00 с |

Выбран A073 f0: узкая естественная стойка (0.21 м), руки опущены, margin положительный, 6/6 капсул в контакте.

## anchor с q_rest_work

`anchor_work = −w · mean(((q − q_rest_work) / half_range)²)`, half_range=(hi−lo)/2, вес **w = 0.5**.

Обоснование веса (замеры до старта, `measure_work_contrib.py`, BC+DAgger):

| режим | dev ((q−q_work)/hr)²/шаг | anchor w=0.5 /шаг | доля pose |
|---|---|---|---|
| stand_work (BC сидит на q_work) | 0.0001 | −0.00005 | ~0 % |
| walk cand0 (BC падает 0.22 с) | 0.1149 | −0.0575 | 18 % |
| walk cand5 (BC 0.91 с) | 0.0643 | −0.032 | 7.7 % |
| ZERO action (T-поза) на stand_work | 0.0260 | −0.013 | — |

Per-episode (w=0.5): BC STAND_work — anchor −0.00 (политика уже в рабочей стойке; штрафа нет, награда за позу
не добавляется); ZERO action — anchor −1.96 (T-поза наказывается: legs −1.144, torso −0.149, arms −0.663);
WALK cand5 — anchor −0.89 (legs −0.598, torso −0.062, arms −0.233) = 7.7 % pose-вклада.
w=1.0 дал бы ~15 % на ходу и −3.9 для T-позы; w=0.5 выбран как «заметно наказывает T-позу, не касаясь ходьбы».
Наблюдение по группам суставов логируется (`gr_anchor_legs/torso/arms`).

## STAND_work (новая метрика)

`eval_stand_work`: клип stand_work_clip, старт с q_rest_work (frame 0), 50 эпизодов, 5 с cap; доля эпизодов ≥4 с,
dev = mean((q−q_rest_work)/hr)². PD-бейзлайн (ctrl=q_rest_work) = 5.00 с; zero-action 5.00 с (T-поза).
Старая `eval_stand` (stand_clip = walk1 f0) — LEGACY, не используется.

## 0-step (BC+DAgger, 1050 эп. + 50 stand_work)

WALKING **0.037**, guard .037, gait_cycle .660, surv .90±.39, MPJPE .143, flight .074, frozen 0;
**STAND_work 1.77 ± 0.00** (dev .0001, ≥4 с 0 %). Пороги: 100k ≥1.5× → **2.66 с**; 200k ≥3× → **5.31 с** (выше 5 с cap →
эквивалент «держать до конца эпизода»; в отчёте указывать обе формы: 3× и «упёрлись в cap 5 с»).
