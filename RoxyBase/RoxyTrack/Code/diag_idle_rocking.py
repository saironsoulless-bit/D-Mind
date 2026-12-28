"""diag_idle_rocking.py — «на гифке она не стоит, а перекатывается»: что происходит в idle (distill 12 с).

Покадрово: tilt (torso up), CoM xz, support margin (lat/fwd), высота h, контакт (ncon),
углы голеностопов (Foot_X/Y/Z L/R), колен, бёдер; пятка/носок (Toe) высоты;
амплитуда качания (std/range), период (нули CoM).
"""
import sys, os, json
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
import numpy as np, torch
import eval_idle as EV
from track_env import RoxyTrackEnv
from eval_vel import load_pol
from world_com import support_margins
from eval_ramp import torso_up_y

BC = os.path.join(os.path.dirname(HERE), 'Data', 'bc')


def main():
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    pol, ck = load_pol(os.path.join(BC, 'distill_policy.pt'))
    env._cache.clear(); env.set_clip(EV.IDLE_NPZ); env.reset(frame=0)
    print('clip T', env.T, 'idle npz', EV.IDLE_NPZ)
    rows = []
    for k in range(env.T - 1):
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi))
        pos, quat, tilt, fy = env.model_state()
        com = env.d.subtree_com[1]
        lat, fwd, _ = support_margins(env)
        h = float(env.d.qpos[1])
        ncon = int(env.policy_ncon())
        rows.append(dict(t=round(k / 30.0, 3), tilt=round(float(tilt), 2), com_x=round(float(com[0]), 4),
                         com_z=round(float(com[2]), 4), lat=round(float(lat), 4), fwd=round(float(fwd), 4),
                         h=round(h, 4), ncon=ncon))
        if h < 0.6 or torso_up_y(quat) < EV.ET_TILT:
            print('FALL at', k / 30.0); break
    n = len(rows)
    tilt = np.array([x['tilt'] for x in rows]); cx = np.array([x['com_x'] for x in rows]); cz = np.array([x['com_z'] for x in rows])
    lat = np.array([x['lat'] for x in rows]); fwd = np.array([x['fwd'] for x in rows]); hh = np.array([x['h'] for x in rows])
    nc = np.array([x['ncon'] for x in rows])
    out = dict(n=n, surv=round(n / 30.0, 2), tilt_mean=round(float(tilt.mean()), 2), tilt_max=round(float(tilt.max()), 2),
               tilt_min=round(float(tilt.min()), 2), tilt_range=round(float(tilt.max() - tilt.min()), 2),
               com_x_range=round(float(cx.max() - cx.min()), 4), com_z_range=round(float(cz.max() - cz.min()), 4),
               com_x_std=round(float(cx.std()), 4), com_z_std=round(float(cz.std()), 4),
               lat_min=round(float(lat.min()), 4), lat_max=round(float(lat.max()), 4),
               fwd_min=round(float(fwd.min()), 4), fwd_max=round(float(fwd.max()), 4),
               h_min=round(float(hh.min()), 4), h_max=round(float(hh.max()), 4),
               ncon_counts={str(int(v)): int((nc == v).sum()) for v in sorted(set(nc))},
               tail_tilt=[round(float(x), 1) for x in tilt[-60:][::5]],
               head_tilt=[round(float(x), 1) for x in tilt[:60][::5]])
    print(json.dumps(out))
    json.dump(out, open(os.path.join(BC, 'diag_idle_rocking.json'), 'w'), indent=1)
    # print a compact time series every 0.5s
    for i in range(0, n, 15):
        x = rows[i]
        print('t %5.2f tilt %5.2f com_x %+.4f com_z %+.4f lat %+.4f fwd %+.4f h %.4f ncon %d' % (
            x['t'], x['tilt'], x['com_x'], x['com_z'], x['lat'], x['fwd'], x['h'], x['ncon']))


if __name__ == '__main__':
    main()
