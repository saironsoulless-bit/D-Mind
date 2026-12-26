"""g1gain_slide_check.py — quantify foot sliding for the stand-start policy.

Если обе стопы в контакте и едут по полу — это скольжение, а не шаг.
"""
import sys, os
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain.xml')
import numpy as np
import torch
from track_env import RoxyTrackEnv
from bc_train_fast import Policy

BC = os.path.join(os.path.dirname(HERE), 'Data', 'bc')


def load(path):
    ck = torch.load(path, weights_only=False)
    p = Policy(ck['obs_dim'], ck['act_dim'], ck.get('hidden', 256))
    p.load_state_dict({k: v for k, v in ck['state_dict'].items() if not k.startswith('log_std')}, strict=False)
    p.eval(); return p


def main(ckpt):
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    pol = load(ckpt); m = env.m
    env._cache.clear(); env.set_clip(os.path.join(BC, 'stand_work_clip.npz')); env.reset(frame=0)
    lg = [i for i, g in enumerate(env._sole) if 'Left' in m.geom(g).name]
    rg = [i for i, g in enumerate(env._sole) if 'Right' in m.geom(g).name]
    prevL = prevR = None; slideL = []; slideR = []; vf = []; cont = []; liftL = []; liftR = []
    for k in range(150):
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi))
        ys = np.asarray(env._sole_heights(env.d))
        cL = float(np.mean([env.d.geom_xpos[g][[0, 2]] for g in lg], axis=0).tolist() +
                   [0]) if False else np.mean([env.d.geom_xpos[g][[0, 2]] for g in lg], axis=0)
        cR = np.mean([env.d.geom_xpos[g][[0, 2]] for g in rg], axis=0)
        if prevL is not None:
            slideL.append(float(np.linalg.norm(cL - prevL)) * 30); slideR.append(float(np.linalg.norm(cR - prevR)) * 30)
        prevL, prevR = cL.copy(), cR.copy()
        liftL.append(float(np.min(ys[lg]))); liftR.append(float(np.min(ys[rg])))
        w, x, y, z = env.d.qpos[3:7]
        yaw = float(np.arctan2(2 * (w * y + x * z), 1 - 2 * (y * y + z * z)))
        vf.append(float(env.d.qvel[0]) * np.sin(yaw) + float(env.d.qvel[2]) * np.cos(yaw))
        cont.append((int(liftL[-1] < 0.005), int(liftR[-1] < 0.005)))
        if env.d.qpos[1] < 0.6: break
    print('ckpt', os.path.basename(ckpt), '| frames', len(vf), '| surv %.2f s' % (len(vf) / 30))
    print('vfwd mean %.3f | foot horizontal speed: L mean %.3f m/s, R mean %.3f m/s (0=stepping without slip)' % (np.mean(vf), np.mean(slideL), np.mean(slideR)))
    print('foot clearance: L max %.3f m, R max %.3f m | contacts L-only %d R-only %d both %d none %d' % (
        max(liftL), max(liftR), sum(1 for c in cont if c == (1, 0)), sum(1 for c in cont if c == (0, 1)),
        sum(1 for c in cont if c == (1, 1)), sum(1 for c in cont if c == (0, 0))))


if __name__ == '__main__':
    ck = sys.argv[1] if len(sys.argv) > 1 else os.path.join(BC, 'ppo_vel_g1gain_stand.pt')
    main(ck)
