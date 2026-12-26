"""ppo_vel_g1gain_gait.py — диагностический ран: тот же ppo_vel.py на g1gain (порог 5°), но
reward перебалансирован против вырожденного оптимума «наклон + скольжение без шага»:

    r_vel вес 0.6 (было 1.0) — цель .5 м/с
    r_gait вес 2.5 (было .3) — смена опоры (шаг)
    r_up 0.5 (было .3), alive 0.5, без штрафа за tilt (r_up уже даёт наклон)

Запуск: python ppo_vel_g1gain_gait.py --steps 400000 --clip_mode stand ... (те же аргументы, что ppo_vel.py)
"""
import sys, os
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import g1gain_env
g1gain_env.use_g1gain()
import ppo_vel
# перебалансировка reward
ppo_vel.W_VEL = 0.6
ppo_vel.W_GAIT = 2.5
ppo_vel.W_UP = 0.5
ppo_vel.W_ALIVE = 0.5
print('reward rebalanced: W_VEL %.2f W_GAIT %.2f W_UP %.2f W_ALIVE %.2f' % (
    ppo_vel.W_VEL, ppo_vel.W_GAIT, ppo_vel.W_UP, ppo_vel.W_ALIVE), flush=True)

if __name__ == '__main__':
    ppo_vel.main()
