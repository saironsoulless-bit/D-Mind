"""diag_fall_stage2e.py — приказ (9) п.2: диагностика падения stage2e ck200k на 3.77 с.

Покадрово: t, height, tilt, vfwd, миров. CoM margin (hull), lateral/fwd margin, contacts L/R, alt, CoM offset от опоры.
Направление падения: forward (z) vs lateral (x); наклон/дрейф CoM на 3.5–3.77 с.
"""
import sys, os
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
import numpy as np
import torch
from track_env import RoxyTrackEnv
from eval_vel import load_pol
from world_com import support_margin, support_margins

BC = os.path.join(os.path.dirname(HERE), 'Data', 'bc')


def main(ckpt):
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    pol, ck = load_pol(ckpt)
    env._cache.clear(); env.set_clip(os.path.join(BC, 'stand_work_clip.npz')); env.reset(frame=0)
    rows = []
    for k in range(150):
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi))
        h = float(env.d.qpos[1]); _, quat, tilt, _ = env.model_state()
        w, x, y, z = env.d.qpos[3:7]
        yaw = float(np.arctan2(2 * (w * y + x * z), 1 - 2 * (y * y + z * z)))
        vx, vz = float(env.d.qvel[0]), float(env.d.qvel[2])
        vfwd = vx * np.sin(yaw) + vz * np.cos(yaw); vlat = vx * np.cos(yaw) - vz * np.sin(yaw)
        mg = support_margin(env); lat, fwd, xi = support_margins(env)
        ys = env._sole_heights(env.d); nm = env.m.geom
        lh = min(ys[i] for i, g in enumerate(env._sole) if 'Left' in nm(g).name)
        rh = min(ys[i] for i, g in enumerate(env._sole) if 'Right' in nm(g).name)
        com = env.d.subtree_com[1]
        rows.append(dict(t=round(k / 30.0, 2), h=round(h, 3), tilt=round(float(tilt), 1), vfwd=round(vfwd, 3), vlat=round(vlat, 3),
                         margin=round(float(mg), 4), lat=round(float(lat), 4) if lat is not None else None,
                         fwd=round(float(fwd), 4) if fwd is not None else None,
                         com_x=round(float(com[0]), 3), com_z=round(float(com[2]), 3),
                         lc=int(lh < 0.005), rc=int(rh < 0.005), yaw=round(float(np.degrees(yaw)), 1)))
        if h < 0.6: break
    print('ckpt', os.path.basename(ckpt), 'frames', len(rows), 'surv %.2f' % (len(rows) / 30))
    print(' t     h     tilt  vfwd  vlat   margin  lat     fwd    com_x  com_z  lc rc')
    for o in rows[::5] + rows[-6:]:
        print('%.2f %.3f %.1f %+.2f %+.2f %+.4f %s %s %.3f %.3f %d %d' % (
            o['t'], o['h'], o['tilt'], o['vfwd'], o['vlat'], o['margin'],
            ('%+.3f' % o['lat']) if o['lat'] is not None else '  -  ',
            ('%+.3f' % o['fwd']) if o['fwd'] is not None else '  -  ',
            o['com_x'], o['com_z'], o['lc'], o['rc']))
    import json
    json.dump(rows, open(os.path.join(BC, 'diag_fall_stage2e.json'), 'w'), indent=1)
    print('\nKPI: margin first %.3f -> last %.3f (min %.3f) | tilt last %.1f | vfwd last %.2f | vlat last %.2f' % (
        rows[5]['margin'], rows[-1]['margin'], min(r['margin'] for r in rows), rows[-1]['tilt'], rows[-1]['vfwd'], rows[-1]['vlat']))
    print('com z drift: %.3f -> %.3f (delta %+.3f) | com x drift %.3f -> %.3f' % (
        rows[0]['com_z'], rows[-1]['com_z'], rows[-1]['com_z'] - rows[0]['com_z'], rows[0]['com_x'], rows[-1]['com_x']))
    print('contacts: both %d, L-only %d, R-only %d, none %d' % (
        sum(1 for r in rows if r['lc'] and r['rc']), sum(1 for r in rows if r['lc'] and not r['rc']),
        sum(1 for r in rows if r['rc'] and not r['lc']), sum(1 for r in rows if not r['lc'] and not r['rc'])))


if __name__ == '__main__':
    main(sys.argv[1] if len(sys.argv) > 1 else os.path.join(BC, 'ppo_vel_shape_2e_ck200k.pt'))
