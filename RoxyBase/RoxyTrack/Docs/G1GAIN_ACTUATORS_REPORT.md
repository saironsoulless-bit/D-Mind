# Актуаторы Roxy по образцу G1: порог насыщения 5° (gain пересчитан), PPO pure-velocity 400k

Дата: 2026-12-26 23:50. Код: `make_g1gain_xml.py` → `roxy_track_v3_g1gain.xml`, `g1gain_env.py`,
`g1gain_canon.py`, `g1gain_gate_check.py`, `g1gain_idle_check.py`, `ppo_vel_g1gain.py`.
Артефакты: `eval_g1gain.json`, `eval_g1gain50.json`, `eval_orig_same_nep.json`, `eval_idle_g1gain.json`,
`ppo_vel_g1gain.log`, `ppo_vel_g1gain_slices.json`, `ppo_vel_g1gain_log.json`, чекпоинты.

## Зафиксировано (приказ)

- **Пайплайн работает**: G1 (MuJoCo Menagerie, gain 500, forcerange 5–139) на нашей PPO/velocity-обвязке дал
  **.47–.54 м/с**, настоящие шаги (подъём стоп .23–.32 м, alt 4), KL median .057.
- **Проблема — модель Roxy**: gain 124602 → порог насыщения .34° (в 30–50× жёстче G1); масса 96.7 (анатомия —
  не менять); подошвы 6 капсул; пики inverse dynamics 2087 Н·м.
- MVP (distill 12 с, gate .110) — эталон, не трогать; obs 219, ретаргет, датасет — не трогать.

## Что сделано: пересчёт gain

`make_g1gain_xml.py`: `kp_new = forcerange / THRESH_RAD`, `kv_new = kv_old·sqrt(kp_new/kp_old)` (ζ=1 сохранён);
**THRESH_RAD = 5° = 0.0873 рад** для всех суставов. forcerange сохранён (hip 750 / knee 450 / ankle 250 / toe 60 / torso 350).
Масса/геометрия/контакты не менялись.

| сустав | kp было | kp стало | kv стало | forcerange | порог |
|---|---|---|---|---|---|
| Left_leg_X (hip) | 124602 | **8594** | 327.2 | 750 | 5.0° |
| Left_Knee_X | 37478 | **5157** | 139.0 | 450 | 5.0° |
| Left_Foot_X | 5081 | **2865** | 38.2 | 250 | 5.0° |
| Left_Toe_X | 4270 | **688** | 17.1 | 60 | 5.0° |
| Spine_X | 85673 | **4011** | 185.4 | 350 | 5.0° |

**Почему 5°, а не 10°**: скан `_g1gain_sweep.py` (PD-hold q_rest_work с рефлексами .3×):
порог 3° → 5.00 с; **5° → 5.00 с** (h_min .862); 10° → 2.33 с; 15° → 2.03 с; оригинал → 5.00 с.
10–15° ломают стойку → выбран 5° (нижняя граница приказа 5–15°).

## Проверки (а, б, в)

**(а) PD-hold q_rest_work: 5.00 с** (h_min .8627) при пороге 5° — стойка не сломалась.

**(б) gate_policy / distill_policy на новом gain — НЕ деградировали, а выросли:**
| метрика (канон. eval_ramp) | orig XML | g1gain (5°) |
|---|---|---|
| gate WALKING (n_ep=50) | .110 | **.157** |
| gate WALKING (n_ep=10) | .100 | **.171** |
| distill WALKING (n_ep=10) | .029 | **.071** |
| gate STAND_work | 5.00 / frac 1.00 | **5.00 / frac 1.00** |
| distill STAND_work | 5.00 / frac 1.00 | **5.00 / frac 1.00** |
| distill IDLE (eval_idle, full clip f0) | 12.03 с | **12.03 с** (MPJPE .010) |
| gate survival (10 эп.) | 1.13±.90 | 1.20±.87 (gait .524) |
| flight (10 эп.) | .079 | .020 |

→ **переобучение BC/DAgger не понадобилось**: старые gate/distill на новом gain работают и даже чуть лучше
(меньше flight, выше MPJPE-доля ходьбы). MVP не трогали.

**(в) σ в линейной зоне**: при gain 8594 (hip) порог 5°=.0873 рад;
σ=.04 рад → τ=344 Нм (46% forcerange) — в линейной зоне; эквивалент σ_angle=.04 → 2.29° < 5°.
В σ=.2 в a-единицах при α=.2 рад: σ·α=.04 рад — то же самое.
(Старый контракт: σ=.025 рад = 1.43° при пороге .34° — в 4.2× больше порога.)

## PPO pure-velocity на новых актуаторах (идёт)

`ppo_vel_g1gain.py` → тот же `ppo_vel.py`: obs 219, init gate_policy, reward r_vel 1.0 (.5) + r_up .3 + alive .5 +
gait .3, σ=.04, lr 5e-5 (адаптивный, floor 1e-7), KL .08, 400k, 10 эп. на срез.
Смоук: KL .186 → .058–.079 к 10k (сходится), eval@10k surv 1.22.
Критерий: .5 м/с, 5 с, gait ≥.6, tilt ≤15°, frozen 0.

## Если не даст .5/5с — следующий шаг (по приказу)
подошвы (6 капсул → 8–10, как G1), CoM (ниже через согнутые колени), torque с правильным gain.
Не менять массу 96.7 без проверки по Unity-мешам; не возвращать lateral/yaw/curriculum/CPG-без-abduction/σ=.005.
