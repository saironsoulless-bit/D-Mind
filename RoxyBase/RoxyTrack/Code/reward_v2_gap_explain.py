"""reward_v2_gap_explain.py — почему шаг проигрывает: разложение разницы стояние vs шаг по термам."""
import json, os
import numpy as np

BC = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'Data', 'bc')
d = json.load(open(os.path.join(BC, 'reward_v2_arith.json')))
W0 = {'alive': 0.5, 'r_vel': 1.0, 'r_up': 0.3, 'r_gait': 1.0, 'r_lift': 1.5, 'r_ds': 0.4, 'r_shuf': 0.25,
      'r_com': 0.5, 'r_root_prog': 0.4, 'r_lock': 0.6, 'r_yaw_rate': 0.15, 'r_stall': 0.0, 'r_slide': 0.8,
      'r_timing': 1.0, 'r_tilt': 1.0}
TERMS = list(W0)


def pick(scen, key=''):
    return [o for o in d if o['scenario'] == scen and key in o['ckpt']]


stand = pick('стояние')
steps = [o for o in pick('шаг') if '3e' not in o['ckpt']]
print('%-10s %10s %10s %10s' % ('term', 'stand(max)', 'step(min)', 'diff(step-stand)'))
for k in TERMS:
    s = max(o['terms'][k] for o in stand)
    w = min(o['terms'][k] for o in steps)
    print('%-10s %+10.3f %+10.3f %+10.3f' % (k, s, w, w - s))
print()
for o in d:
    print('%-34s %-8s rew %+.3f' % (o['ckpt'], o['scenario'], o['rew_mean']))
