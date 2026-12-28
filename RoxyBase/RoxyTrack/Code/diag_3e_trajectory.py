"""diag_3e_trajectory.py — приказ (12) п.2: диагностика 3e (reward hacking?) vs 3d ck301k.

Метрики покадрово: root (x,z) trajectory, root_disp (евклид от старта), path length, yaw, dyaw,
vfwd (проекция на ТЕКУЩИЙ heading), v_progress (проекция на НАЧАЛЬНЫЙ heading),
tilt, alt, lift. Сравнение 3e финал vs 3d ck301k vs 3d финал.
"""
import sys, os, json
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
import numpy as np
import torch
from track_env import RoxyTrackEnv
from eval_vel import load_pol
from eval_shape_sole import foot_heights
from ppo_vel import foot_contacts, yaw_of

BC = os.path.join(os.path.dirname(HERE), 'Data', 'bc')


def run(env, ckf, steps=450):
    pol, ck = load_pol(os.path.join(BC, ckf))
    env._cache.clear(); env.set_clip(os.path.join(BC, 'stand_work_clip_15s.npz')); env.reset(frame=0)
    p0 = env.d.qpos[[0, 2]].copy()
    yaw0 = yaw_of(env.d.qpos[3:7])
    path = 0.0; prev = p0.copy(); rows = []
    alt = 0; last = None
    for k in range(steps):
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi))
        p = env.d.qpos[[0, 2]].copy()
        path += float(np.linalg.norm(p - prev)); prev = p.copy()
        yaw = yaw_of(env.d.qpos[3:7])
        vx, vz = float(env.d.qvel[0]), float(env.d.qvel[2])
        vfwd = vx * np.sin(yaw) + vz * np.cos(yaw)
        vprog = vx * np.sin(yaw0) + vz * np.cos(yaw0)
        _, quat, tilt, _ = env.model_state()
        hl, hr = foot_heights(env); lc, rc = foot_contacts(env)
        s = 'L' if (lc and not rc) else ('R' if (rc and not lc) else None)
        if s is not None and last is not None and s != last: alt += 1
        if s is not None: last = s
        rows.append(dict(t=round(k / 30.0, 2), x=round(float(p[0]), 3), z=round(float(p[1]), 3),
                         disp=round(float(np.linalg.norm(p - p0)), 3), yaw=round(float(np.degrees(yaw)), 1),
                         dyaw=round(float(np.degrees(np.arctan2(np.sin(yaw - yaw0), np.cos(yaw - yaw0)))), 1),
                         vfwd=round(vfwd, 3), vprog=round(vprog, 3), tilt=round(float(tilt), 1),
                         alt=alt, lift=round(max(hl, hr), 3)))
        if env.d.qpos[1] < 0.6 or float(tilt) >= 25.0: break
    n = len(rows)
    out = dict(ckpt=ckf, surv_s=round(n / 30.0, 2), root_disp=rows[-1]['disp'], path_len=round(path, 2),
               vfwd_mean=round(float(np.mean([r['vfwd'] for r in rows])), 3),
               vprog_mean=round(float(np.mean([r['vprog'] for r in rows])), 3),
               yaw_abs_mean=round(float(np.mean([abs(r['yaw']) for r in rows])), 1),
               yaw_range=[round(min(r['yaw'] for r in rows), 0), round(max(r['yaw'] for r in rows), 0)],
               alt=int(alt), **{'lift_max': round(float(max(r['lift'] for r in rows)), 3)})
    print('%-30s %s' % (ckf, json.dumps(out)))
    return out, rows


def main():
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    res = {}
    for ckf in ('ppo_vel_shape_3e.pt', 'ppo_vel_shape_3d_ck301k.pt', 'ppo_vel_shape_3d.pt', 'ppo_vel_shape_3f.pt'):
        o, rows = run(env, ckf); res[ckf] = dict(summary=o, rows=rows)
        print('  samples:')
        for i in (0, 60, 120, 180, 270, 360, len(rows) - 1):
            if i < len(rows):
                r0 = rows[i]
                print('    t %.1f root (%+.2f,%+.2f) disp %.2f yaw %+.0f dyaw %+.0f vfwd %+.2f vprog %+.2f tilt %.0f alt %d'
                      % (r0['t'], r0['x'], r0['z'], r0['disp'], r0['yaw'], r0['dyaw'], r0['vfwd'], r0['vprog'], r0['tilt'], r0['alt']))
    json.dump(res, open(os.path.join(BC, 'diag_3e_trajectory.json'), 'w'), indent=1)
    print('saved diag_3e_trajectory.json')


if __name__ == '__main__':
    main()
