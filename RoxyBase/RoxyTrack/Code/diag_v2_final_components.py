"""diag_v2_final_components.py — покомпонентный разбор ФИНАЛЬНОГО v2 (798720) и 401k:
single-support: сколько L-only / R-only, альтернации >5 кадров, высота стопы, root path/net, slide,
tilt, а также сравнение deterministic vs sampling sigma=.04 (обучение видит шумную политику).
"""
import sys, os, json
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import numpy as np, torch
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
from track_env import RoxyTrackEnv
from eval_vel import load_pol
import ppo_vel_shape_v2 as P

BC = os.path.join(os.path.dirname(HERE), 'Data', 'bc')
CLIP = os.path.join(BC, 'stand_work_clip_15s.npz')
ROWS = [{'clip_id': 'stand', 'npz': CLIP, 'dataset': 'SOMA'}]


def analyze(env, ck, noise=0.0, seed=0, steps=450):
    pol, _ = load_pol(os.path.join(BC, ck))
    P.PUSH_ON = False
    rng = np.random.default_rng(seed)
    roll = P.ShapedRoll(env, ROWS, rng); ob = roll.reset(ROWS)
    sl = []; tl = []; sing = []; hh = []; vv = []; term = False
    pos = [env.d.qpos[[0, 2]].copy()]
    n = 0
    for k in range(steps):
        with torch.no_grad():
            a = pol(torch.as_tensor(ob[None], dtype=torch.float32)).numpy()[0]
        if noise > 0: a = a + rng.normal(0, noise, a.shape)
        ob, rew, term, trunc, info = roll.step(np.clip(a, env.lo, env.hi)); n += 1
        sl.append(info['slide_v']); tl.append(info['tilt']); vv.append(info['vprog']); hh.append(info['foot_h'])
        lc, rc = info['lc'], info['rc']
        sing.append('L' if (lc and not rc) else ('R' if (rc and not lc) else None))
        pos.append(env.d.qpos[[0, 2]].copy())
        if term or trunc: break
    pos = np.array(pos)
    path = float(np.sum(np.linalg.norm(np.diff(pos, axis=0), axis=1))); net = float(np.linalg.norm(pos[-1] - pos[0]))
    cnt = {}; segs = []
    for s in sing: cnt[s] = cnt.get(s, 0) + 1
    i = 0
    while i < len(sing):
        j = i
        while j < len(sing) and sing[j] == sing[i]: j += 1
        if sing[i] is not None: segs.append((sing[i], j - i))
        i = j
    big = [s for s in segs if s[1] > 5]
    alt = sum(1 for a, b in zip(big, big[1:]) if a[0] != b[0])
    return dict(ck=ck, noise=noise, seed=seed, n=n, surv=round(n / 30.0, 2), vfwd=round(float(np.mean(vv)), 3),
                slide=round(float(np.mean(sl)), 3), tilt_max=round(float(np.max(tl)), 1),
                single_frac=round(1.0 - cnt.get(None, 0) / max(1, n), 2),
                L_only=cnt.get('L', 0), R_only=cnt.get('R', 0), both_or_none=cnt.get(None, 0),
                alt_filt=roll.n_alt_filt, alt_by_segments=alt,
                n_segments=len(segs), long_segments=[[s[0], s[1]] for s in big][:12],
                path=round(path, 2), net=round(net, 2), lift_max=round(float(np.max(hh)), 3),
                lift_mean=round(float(np.mean(hh)), 3))


if __name__ == '__main__':
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    out = {}
    for ck in ('ppo_vel_shape_v2.pt', 'ppo_vel_shape_v2_ck700k.pt', 'ppo_vel_shape_v2_ck401k.pt'):
        for noise, sd in ((0.0, 0), (0.04, 0), (0.04, 1)):
            o = analyze(env, ck, noise, sd); out['%s|noise%.2f|sd%d' % (ck, noise, sd)] = o
            print(json.dumps(o), flush=True)
    json.dump(out, open(os.path.join(BC, 'diag_v2_final_components.json'), 'w'), indent=1)
