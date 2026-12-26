"""ppo_vel_g1gain.py — запуск pure-velocity PPO (ppo_vel.py) на новых актуаторах (g1gain XML, порог 5°).

Патчит roxy_model.POS_XML до создания среды; остальное — тот же ppo_vel.py:
obs 219, init gate_policy, reward r_vel 1.0 (.5) + r_up .3 + alive .5 + gait .3, σ, lr, KL — из аргументов.
σ=.025 рад = 1.43° при новом gain → τ=8594·.025=215 Нм (29% forcerange) — в линейной зоне (порог 5°=.0873 рад).
Эквивалент приказного σ=.2 в a-единицах при α=0.2 рад: σ_angle=.04 рад=2.29°, τ=344 Нм (46%) — тоже линейно.
"""
import sys, os
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import g1gain_env
g1gain_env.use_g1gain()
import ppo_vel
import roxy_model
print('XML:', roxy_model.POS_XML, flush=True)

if __name__ == '__main__':
    ppo_vel.main()
