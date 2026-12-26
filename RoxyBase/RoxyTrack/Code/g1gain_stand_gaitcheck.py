"""g1gain_stand_gaitcheck.py — что делает политика stand-start: шагает или скользит?

Метрики на роллауте: высоты стоп (min/max), подъём, контакты L/R/none, смена опоры, vfwd, tilt.
Показывает, есть ли отрыв стоп (шаг) или только скольжение по полу.
"""
import sys, os
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import roxy_model
if '--orig' not in sys.argv:
    roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain.xml')
import numpy as np
import torch
from track_env import RoxyTrackEnv
from bc_train_fast import Policy

BC = os.path.join(os.path.dirname(HERE), 'Data', 'bc')
CKPT = sys.argv[1] if len(sys.argv) > 1 and not sys.argv[1].startswith('--') else os.path.join(BC, 'ppo_vel_g1gain_stand.pt')


def load(path):
    ck = torch.load(path, weights_only=False)
    p = Policy(ck['obs_dim'], ck['act_dim'], ck.get('hidden', 256))
    p.load_state_dict({k: v for k, v in ck['state_dict'].items() if not k.startswith('log_std')}, strict=False)
    p.eval(); return p


def main():
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    pol = load(CKPT)
    m = env.m
    lf = m.body('Left_Foot').id if any(m.body(i).name == 'Left_Foot' for i in range(m.nbody)) else None
    # use sole geom heights: _sole_heights returns per-sole min y
    env._cache.clear(); env.set_clip(os.path.join(BC, 'stand_work_clip.npz')); env.reset(frame=0)
    names = [g for g in env._sole]
    left_sole = [i for i, g in enumerate(names) if 'Left' in m.geom(g).name]
    right_sole = [i for i, g in enumerate(names) if 'Right' in m.geom(g).name]
    ysL = []; ysR = []; vf = []; tilt = []; hs = []; cont = []
    for k in range(150):
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi))
        ys = np.asarray(env._sole_heights(env.d))
        ysL.append(float(np.min(ys[left_sole]))); ysR.append(float(np.min(ys[right_sole])))
        _, quat, tl, _ = env.model_state(); tilt.append(tl); hs.append(float(env.d.qpos[1]))
        vx, vz = float(env.d.qvel[0]), float(env.d.qvel[2])
        yaw = float(np.arctan2(2 * (env.d.qpos[3] * env.d.qpos[5] + env.d.qpos[4] * env.d.qpos[6]), 1 - 2 * (env.d.qpos[4] ** 2 + env.d.qpos[6] ** 2))) if False else 0.0
        # yaw around up=y: forward = (sin, cos) in (x,z)
        w, x, y, z = env.d.qpos[3:7]
        yaw = float(np.arctan2(2 * (w * y + x * z), 1 - 2 * (y * y + z * z)))
        vf.append(vx * np.sin(yaw) + vz * np.cos(yaw))
        cont.append((int(min(ys[left_sole]) < 0.005), int(min(ys[right_sole]) < 0.005)))
        if env.d.qpos[1] < 0.6: break
    ysL = np.array(ysL); ysR = np.array(ysR); vf = np.array(vf); tilt = np.array(tilt); hs = np.array(hs)
    print('ckpt', os.path.basename(CKPT))
    print('surv %.2f s | vfwd mean %.3f max %.3f | tilt mean %.1f | h min %.3f' % (len(ysL) / 30, vf.mean(), vf.max(), tilt.mean(), hs.min()))
    print('foot clearance: L %.3f..%.3f (lift %.3f m) | R %.3f..%.3f (lift %.3f m)' % (ysL.min(), ysL.max(), ysL.max() - ysL.min(), ysR.min(), ysR.max(), ysR.max() - ysR.min()))
    print('contacts: L-only %d, R-only %d, both %d, none %d (of %d frames)' % (
        sum(1 for c in cont if c == (1, 0)), sum(1 for c in cont if c == (0, 1)), sum(1 for c in cont if c == (1, 1)), sum(1 for c in cont if c == (0, 0)), len(cont)))
    print('vfwd first 20 frames:', np.round(vf[:20], 2))
    print('lift L per frame (max in window of 10):', np.round([ysL[i:i + 10].max() for i in range(0, len(ysL), 10)], 3)[:15])


if __name__ == '__main__':
    main()
