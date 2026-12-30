"""lipm_oracle_trace.py — трасса лучшего oracle (T .6, vdes .2, k .05, hsw .05): что ломается."""
import sys, os, json
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import numpy as np
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
from track_env import RoxyTrackEnv
from ppo_vel import foot_contacts
import lipm_oracle as L

if __name__ == '__main__':
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= .3; r.damper *= .3; r.vest_k *= .3
    o = L.LipmOracle(env, T=0.6, vdes=0.2, k=0.05, hsw=0.05, iters=6)
    o.reset(0)
    for k in range(int(3.0 * 30)):
        ctrl, info = o.step(k / 30.0)
        env.step(np.clip(ctrl, env.lo, env.hi))
        lc, rc = foot_contacts(env)
        com, v = o.com_v()
        if k % 3 == 0:
            print('t %.2f ph %.2f sw %s s %.2f | com z %.3f y %.3f vz %+.2f | Lc %d Rc %d | tgtL z %.3f tgtR z %.3f | tilt %.1f | h %.3f' % (
                k / 30, info['phase'], info['swing'], info['s'], com[2], com[1], v[2], lc, rc,
                o.targets['L'][2], o.targets['R'][2], env.model_state()[2], env.d.qpos[1]))
        if env.d.qpos[1] < .6 or env.model_state()[1][2] is None:
            break
        if env.d.qpos[1] < .6: break
