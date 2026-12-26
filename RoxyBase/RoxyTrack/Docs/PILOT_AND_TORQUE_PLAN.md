# Приказ 12-26 (4): MVP зафиксирован, пилот на промышленном стеке и torque-actuators

Дата: 2026-12-26 16:40. Статус: MVP зафиксирован; torque-переделка сделана, ран идёт;
пилот на Isaac Lab / MuJoCo Playground — **на этом железе не запускается** (см. ниже), вынесен в план.

## 1. MVP (не трогать)

- `distill_policy.pt` — idle **12.03 с**, MPJPE .012, ncon 6/6.
- `gate_policy.pt` — WALKING **.110**, cos median .940, frozen 0, STAND 5.00 frac 1.00.
- BC walk 1.60 с, cos .99. Все три — на старом контракте (obs 219, position-серво), эталон.

## 2. Зафиксированные выводы (Docs)

- **Позиционный серво — структурный дефект постановки**: gain 124602 (hip) при forcerange 750 → порог
  насыщения 0.006 рад = **0.34°**; 40/48 суставов насыщаются при 1σ (σ=.025 рад). Действие почти бинарное.
- **Нормализация лечит KL, не ходьбу**: `ctrl=q_work+α·a` (α .012) — KL median .057 (было 3.64),
  `ctrl=q_current+α·a` — KL .058; но оба 400k-рана: surv 0.93–1.22 с, vfwd −.48…+.21, **0/21**;
  baseline gate в том же rollout — 1.07 с. т.е. PPO не поднимает выше старта.
- **Tracking-потолок — комбинация насыщения + неустойчивости референса** (не только насыщение):
  inverse dynamics RMS hip 15–206 Нм (лимит 750) — физически ходимо, но пики до 2087 Нм у 3/6 клипов;
  gain-скейлинг не лечил; PD-tracking эталона .77–1.30 с; неустойчивость референса не исключена.
- **Нужен промышленный стек**: Isaac Lab / MuJoCo Playground (humanoid) + torque-актуаторы.

## 3. Пилот на промышленном стеке — реалии этого железа

Проверено (2026-12-26): Python 3.14.8, torch 2.16.0+cpu, **CUDA недоступна**; GPU **NVIDIA GeForce GTX 1060 3GB**;
**WSL не установлена** (Linux-дистрибутивов нет); ОС Windows 10.
- **Isaac Lab** требует Linux + RTX (ray tracing cores) и CUDA-драйвер; на 1060 3GB не запустится ни под WSL, ни нативно.
- **MuJoCo Playground** — JAX/CUDA (jaxlib GPU), на Windows и на 1060 3GB не ставится (официально Linux/GPU).
- Установка пакетов здесь (pip) выполнена для mujoco/torch CPU — GPU-стек недоступен.
- **Вывод: пилот (1–2 недели) нельзя выполнить на этом железе; нужен RTX-класс GPU + Linux/WSL2-дистрибутив
  (или облачная GPU-машина).** Это не отказ от плана: код/сценарии пилота нужно готовить там.

План пилота (когда железо есть):
- среда: Isaac Lab humanoid / MuJoCo Playground + torque-актуаторы; Roxy (21 кость) retargeted;
- цель: **не «ходит», а «трекер работает»**: один walk-клип, DeepMimic-reward (pose/vel/ee/com + ET), PPO 1–2M шагов;
- критерий go/no-go: survival ≥3–5 с, MPJPE ≤0.15 на одном клипе;
- если ≥3 с → переносим distill/gate как init, curriculum, CPG/velocity; если нет → разбираем модель/датасет/ретаргет.

## 4. Torque-actuators в нашем MuJoCo (сделано, идёт ран)

- `make_torque_xml.py` → `roxy_track_v3_torque.xml`: 48 `<motor>` с теми же forcerange (750/450/250/60/350), gear 1,
  ctrlrange = ±forcrane. Масса/геометрия/контакты/подошвы **не изменены**.
- `torque_env.py`: `TorqueEnv` (ctrl=момент Нм); `step_tau(tau, target=NULL)` — на КАЖДОМ подшаге
  τ = clip(tau_res + kp·(target−q) − kv·qd, ±max_tau); kp/kv взяты из старого position-XML.
- **Эквивалентность**: при `substeps=128` (dt=0.26 мс) PD-эмуляция старого серво к целям gate_policy даёт на
  stand_work **surv 5.00 с, h=.863** — точно как position-env; при 16/32/64 подшагах явная PD неустойчива
  (1.3–1.7 с) → взято 128.
- `ppo_torque_vel.py`: action a∈[-1,1]^48 → τ_res = a·max_tau; init residual = 0 → **старт = gate_policy**
  (PD-база по gate-PD). obs 219, reward как pure-velocity (r_vel 1.0 к .5, r_up .3, alive .5, gait .3), σ=.2, lr 5e-5, 400k.
- Смоук: 2048 шагов, KL .0008, init eval surv 1.00 с (walk), vfwd −.905 — старт как gate.
- Полный ран 400k запущен (1 rollout ≈ 57 с → ~3–4 ч).

Критерий приказа: **surv > 2 с** → подтверждает, что дело в актуаторе, наш стек оживает;
**если torque не даёт рост за 400k** → окончательный аргумент за промышленный стек.

## 5. Не делать (соблюдено)
не «ещё 400k» с position+α; не возвращать lateral/yaw/curriculum/CPG-без-abduction/tracking-термы; не менять MVP,
obs 219, физику (кроме torque-переделки), slide; не обещать «завтра ходит».

## ПОПРАВКА / ФИНАЛ (2026-12-26 19:55, ход 52)

**Torque-actuators в MuJoCo сделаны и проверены: роста НЕТ.** `roxy_track_v3_torque.xml` (48 motor, те же forcerange),
`torque_env.py` (ctrl=Нм, per-substep PD, 128 подшагов → эквивалент position 5.00с/.863), `ppo_torque_vel.py`
(residual τ, init=gate_policy через PD-базу), 400k: final surv **1.14 с**, vfwd **−.171**, gait .86, **>2 с — 1/21**;
baseline (residual=0) surv **1.26 с** → PPO не улучшил старт. KL median .053, но скачки до 30.6, lr у пола.
**Это окончательный аргумент за промышленный стек** (пилот Isaac Lab/MuJoCo Playground). На этом железе пилот
не запускается: GTX 1060 3GB, CUDA недоступна, WSL нет, Python 3.14+torch CPU — нужен Linux/WSL2+RTX или облако.
Если и промышленный стек не даст ≥3 с — разбирать Roxy-модель/датасет/ретаргет (отдельный этап).
См. TORQUE_ACTUATORS_REPORT.md, PILOT_AND_TORQUE_PLAN.md.
