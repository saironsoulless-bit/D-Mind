"""lipm_oracle_scan2.py — скан oracle с grid-IK: T 0.6..1.6, hsw .03-.08, k .0-.2, vdes .1-.3."""
import sys, os, json, itertools
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import numpy as np
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
from track_env import RoxyTrackEnv
import lipm_oracle as L

if __name__ == '__main__':
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= .3; r.damper *= .3; r.vest_k *= .3
    out = []
    for T, hs, k, vd in itertools.product([0.8, 1.2, 1.6], [0.03, 0.05, 0.08], [0.05, 0.1, 0.2], [0.15, 0.25]):
        try:
            o = L.LipmOracle(env, T=T, vdes=vd, k=k, hsw=hs, iters=8)
            s, _ = L.run(env, o, seconds=4.0)
            rec = dict(T=T, hsw=hs, k=k, vdes=vd, **s); out.append(rec)
            print(rec, flush=True)
        except Exception as e:
            print('ERR', T, hs, k, vd, str(e)[:120], flush=True)
    out.sort(key=lambda x: (-x['surv'], -x['vfwd']))
    print('\nTOP:')
    for r_ in out[:6]: print(r_)
    json.dump(out, open(os.path.join(L.BC, 'lipm_oracle_scan2.json'), 'w'), indent=1)
