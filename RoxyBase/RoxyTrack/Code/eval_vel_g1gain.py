"""eval_vel_g1gain.py — eval_vel.py на g1gain XML (порог 5°): 21 клип + GIF best/med.

python eval_vel_g1gain.py <ckpt> --tag ppo_vel_g1gain_final --gif 1 --n_ep 21
"""
import sys, os
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import roxy_model
if '--orig' not in sys.argv:
    roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain.xml')
import eval_vel
print('XML:', roxy_model.POS_XML, flush=True)
if __name__ == '__main__':
    eval_vel.main()
