"""lipm_oracle_scan.py — скан параметров LIPM-oracle (T, vdes, k, hsw)."""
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
    grid = list(itertools.product([0.6, 0.8, 1.0, 1.2], [0.1, 0.2, 0.3], [0.0, 0.05, 0.1], [0.05, 0.1, 0.15]))
    for T, vd, k, hs in grid:
        try:
            o = L.LipmOracle(env, T=T, vdes=vd, k=k, hsw=hs, iters=6)
            s, _ = L.run(env, o, seconds=4.0)
            rec = dict(T=T, vdes=vd, k=k, hsw=hs, **s)
            out.append(rec)
            print(rec, flush=True)
        except Exception as e:
            print('ERR', T, vd, k, hs, str(e)[:150], flush=True)
    out.sort(key=lambda x: (-x['surv'], -x['vfwd']))
    print('\nTOP:')
    for r_ in out[:8]: print(r_)
    json.dump(out, open(os.path.join(L.BC, 'lipm_oracle_scan.json'), 'w'), indent=1)
