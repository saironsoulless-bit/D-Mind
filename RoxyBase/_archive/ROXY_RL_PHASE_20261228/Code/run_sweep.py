"""run_sweep.py — приказ (12) п.2: диагностический свип на варианте XML (масса ×0.5 / forcerange ×2 / gain 10°).

Использование:
    python run_sweep.py mass05 [--steps 200000 ...]   # те же аргументы, что ppo_vel_shape.py
Оборачивает ppo_vel_shape.main(): после импорта подменяет roxy_model.POS_XML на sweep-XML.
"""
import sys, os
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)

SWEEP = {'mass05': 'roxy_track_v3_sweep_mass05.xml', 'force2': 'roxy_track_v3_sweep_force2.xml',
         'gain10': 'roxy_track_v3_sweep_gain10.xml', 'scaleg1': 'roxy_track_v3_scaleg1.xml'}

if __name__ == '__main__':
    variant = sys.argv[1]
    sys.argv = [sys.argv[0]] + sys.argv[2:]
    import ppo_vel_shape  # импорт вызывает use_g1gain_sole()
    import roxy_model
    roxy_model.POS_XML = os.path.join(HERE, SWEEP[variant])
    print('SWEEP variant %s -> %s' % (variant, roxy_model.POS_XML), flush=True)
    ppo_vel_shape.main()
