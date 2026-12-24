"""Сверка com-терма до старта: старый root-relative vs мировой margin на ходьбе (задача 0(б))."""
import sys, json, os, csv, numpy as np, torch
sys.path.insert(0, r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from eval_ramp import load_policy
from balance_work import support_margin, MARGIN0

ROOT = r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'
BC = os.path.join(ROOT, 'Data', 'bc')
cands = json.load(open(os.path.join(BC, 'stable_candidates_v2.json'), encoding='utf-8'))['selected_clips']
env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3


def ref_world_margin(env, t):
    """margin опорного полигона референса (концы капсул) на кадре t."""
    env._ensure_ref()
    from balance_work import _hull
    dr = env._dref; m = env.m
    dr.qpos[:] = env.Q[t]; dr.qvel[:] = 0.0
    env.mj.mj_forward(m, dr)
    ys = env._sole_heights(dr)
    dr.qpos[1] -= float(ys.min()); env.mj.mj_forward(m, dr)
    ys = env._sole_heights(dr); pts = []
    for i, g in enumerate(env._sole):
        if ys[i] < 0.01:
            c = dr.geom_xpos[g]; R = dr.geom_xmat[g].reshape(3, 3)
            ax = R[:, 2] * m.geom_size[g, 1]
            for s in (-1, 1):
                pts.append((c[0] + s * ax[0], c[2] + s * ax[2]))
    if len(pts) < 2:
        return -0.5
    H = _hull(pts); com = dr.subtree_com[1]
    best = 1e9; inside = True
    for i in range(len(H)):
        a = H[i]; b = H[(i + 1) % len(H)]
        ex, ez = b[0] - a[0], b[1] - a[1]; L = np.hypot(ex, ez)
        if L < 1e-9: continue
        nx, nz = -ez / L, ex / L
        d = (com[0] - a[0]) * nx + (com[2] - a[1]) * nz
        if d < 0: inside = False
        best = min(best, d)
    return float(best if inside else -abs(best))


def ref_margin_all(env):
    return ref_world_margin(env, env.frame)


bc, _ = load_policy(os.path.join(BC, 'bc_policy.pt'))
rows = []
for c in cands:
    env._cache.clear(); env.set_clip(c['npz']); T = env.T
    # reference margins over all frames
    rm = np.array([ref_world_margin(env, t) for t in range(T)])
    # BC rollout from random starts
    rng = np.random.default_rng(1)
    mgs = []; old = []; steps = 0
    for e in range(6):
        f0 = int(rng.integers(0, max(1, T - 2)))
        env.reset(frame=f0)
        com0 = None
        for k in range(150):
            t = min(env.frame, T - 1)
            with torch.no_grad():
                a = bc(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
            env.step(np.clip(a, env.lo, env.hi))
            t2 = min(env.frame, T - 1)
            mg = support_margin(env); mgs.append(mg); steps += 1
            rows.append((mg, rm[min(t2, T - 1)]))
            if env.d.qpos[1] < 0.6 or env.frame >= T - 1:
                break
    print("%-60s T=%4d ref_margin mean %+.3f p10 %+.3f p90 %+.3f | bc_margin mean %+.3f p10 %+.3f p90 %+.3f | steps %d" % (
        c['clip_id'][-60:], T, rm.mean(), np.percentile(rm, 10), np.percentile(rm, 90),
        np.mean(mgs), np.percentile(mgs, 10), np.percentile(mgs, 90), steps), flush=True)
rows = np.array(rows)
print("\nALL: n=%d | BC margin mean %+.4f p10 %+.4f p50 %+.4f p90 %+.4f" % (len(rows), rows[:, 0].mean(), *np.percentile(rows[:, 0], [10, 50, 90])))
print("ref margin      mean %+.4f p10 %+.4f p50 %+.4f p90 %+.4f" % (rows[:, 1].mean(), *np.percentile(rows[:, 1], [10, 50, 90])))
print("diff (bc-ref)   mean %+.4f p10 %+.4f p50 %+.4f p90 %+.4f" % ((rows[:, 0]-rows[:, 1]).mean(), *np.percentile(rows[:, 0]-rows[:, 1], [10, 50, 90])))
json.dump(dict(bc_margin_mean=float(rows[:, 0].mean()), ref_margin_mean=float(rows[:, 1].mean()),
               n=int(len(rows)), bc_margin_p10=float(np.percentile(rows[:,0],10)), bc_margin_p50=float(np.percentile(rows[:,0],50)),
               bc_margin_p90=float(np.percentile(rows[:,0],90)), ref_margin_p10=float(np.percentile(rows[:,1],10)),
               ref_margin_p50=float(np.percentile(rows[:,1],50)), ref_margin_p90=float(np.percentile(rows[:,1],90))),
          open(os.path.join(BC, 'world_com_walk_check.json'), 'w'), indent=1)
