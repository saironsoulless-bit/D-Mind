"""diag_step_length.py — «шаг» в capture-политиках: реальный перенос стопы или качание тела?
Считаем для single-support сегментов: смещение стопы (swing) ОТНОСИТЕЛЬНО root (Δz, Δx),
перенос в world, и вклад крена (roll) таза.
"""
import sys, os, json, math
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import numpy as np, torch
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
from track_env import RoxyTrackEnv
from eval_ramp import load_policy
from ppo_vel import foot_contacts
import ppo_capture_step as C

BC = C.BC


def analyze(env, pol, steps=240):
    env._cache.clear(); env.set_clip(C.CLIP); env.reset(frame=0)
    single = []; fL = []; fR = []; root = []; tilt = []
    for k in range(steps):
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi))
        lc, rc = foot_contacts(env)
        single.append('L' if (lc and not rc) else ('R' if (rc and not lc) else None))
        ys = env._sole_heights(env.d)
        fL.append((ys[:3].min(), env.d.geom_xpos[[g for g in env._sole if 'Left' in env.m.geom(g).name]][:, 2].mean()))
        fR.append((ys[3:].min(), env.d.geom_xpos[[g for g in env._sole if 'Right' in env.m.geom(g).name]][:, 2].mean()))
        root.append(env.d.qpos[[0, 2]].copy()); tilt.append(float(env.model_state()[2]))
        if env.d.qpos[1] < .6: break
    n = len(single); fL = np.array(fL); fR = np.array(fR); root = np.array(root)
    segs = []; i = 0
    while i < n:
        if single[i] is None: i += 1; continue
        j = i
        while j < n and single[j] == single[i]: j += 1
        if j - i > 5: segs.append((i, j, single[i]))
        i = j
    out = []
    for (i, j, sd) in segs:
        # swing foot = other side
        sw = 'R' if sd == 'L' else 'L'
        ft = fR if sw == 'R' else fL
        lift = float(np.max(ft[i:j, 0]) - np.min(ft[i:j, 0]))
        rel = ft[i:j, 1] - root[i:j, 1]           # foot z relative to root
        travel_rel = float(np.max(rel) - np.min(rel))
        world = float(np.max(ft[i:j, 1]) - np.min(ft[i:j, 1]))
        out.append(dict(i=i, j=j, side=sd, frames=j - i, lift=round(lift, 3),
                        foot_rel_root_travel=round(travel_rel, 3), foot_world_travel=round(world, 3),
                        tilt_max=round(float(np.max(tilt[i:j])), 1)))
    return dict(n=n, segs=out)


if __name__ == '__main__':
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= .3; r.damper *= .3; r.vest_k *= .3
    for f in ('ppo_capture_t3b.pt', 'ppo_capture_t3c.pt', 'ppo_capture_t3c_ck51k.pt',
              'ppo_vel_shape_2e_ck200k.pt'):
        pol, _ = load_policy(os.path.join(BC, f))
        o = analyze(env, pol)
        print('==', f, 'n', o['n'])
        for s in o['segs'][:6]: print('   ', s)
    json.dump({}, open(os.path.join(BC, 'diag_step_length.json'), 'w'))
