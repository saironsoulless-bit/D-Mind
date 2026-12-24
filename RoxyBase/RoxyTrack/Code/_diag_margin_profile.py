import sys, numpy as np, torch
sys.path.insert(0, r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from eval_ramp import load_policy


def hull(P):
    P = sorted(set(map(tuple, P)))
    if len(P) < 3:
        return P

    def cross(o, a, b):
        return (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])
    lo = []
    for p in P:
        while len(lo) >= 2 and cross(lo[-2], lo[-1], p) <= 0:
            lo.pop()
        lo.append(p)
    up = []
    for p in reversed(P):
        while len(up) >= 2 and cross(up[-2], up[-1], p) <= 0:
            up.pop()
        up.append(p)
    return lo[:-1] + up[:-1]


def point_in_hull_margin(pt, H):
    best = 1e9
    inside = True
    for i in range(len(H)):
        a = H[i]; b = H[(i + 1) % len(H)]
        ex, ez = b[0] - a[0], b[1] - a[1]; L = np.hypot(ex, ez)
        if L < 1e-9:
            continue
        nx, nz = -ez / L, ex / L
        d = (pt[0] - a[0]) * nx + (pt[1] - a[1]) * nz
        if d < 0:
            inside = False
        best = min(best, d)
    return best if inside else -abs(best), (nx, nz)


def support(env):
    m = env.m
    ys = env._sole_heights(env.d)
    pts = []
    for i, g in enumerate(env._sole):
        if ys[i] < 0.01:
            c = env.d.geom_xpos[g]; R = env.d.geom_xmat[g].reshape(3, 3)
            ax = R[:, 2] * m.geom_size[g, 1]
            for s in (-1, 1):
                pts.append((c[0] + s * ax[0], c[2] + s * ax[2]))
    if len(pts) < 2:
        return None, None, None
    H = hull(pts); com = env.d.subtree_com[1]
    d, n = point_in_hull_margin((com[0], com[2]), H)
    return H, float(d), n


SW = r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stand_work_clip.npz'
qw = np.load(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\q_rest_work.npy')


def prof(pol, cc=None, n_ep=1):
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    env._cache.clear(); env.set_clip(SW); env.reset(frame=0)
    H, mg, n = support(env); com0 = env.d.subtree_com[1][[0, 2]].copy()
    out = []
    for e in range(n_ep):
        env.reset(frame=0); H, mg, n = support(env); com0 = env.d.subtree_com[1][[0, 2]].copy()
        rows = []
        for k in range(150):
            if cc is not None:
                a = cc.copy()
            else:
                with torch.no_grad():
                    a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
            env.step(np.clip(a, env.lo, env.hi))
            H, mg, n = support(env); com = env.d.subtree_com[1][[0, 2]]
            rows.append((k, float(env.d.qpos[1]), mg, float(com[0] - com0[0]), float(com[1] - com0[1]), n))
            if env.d.qpos[1] < 0.6:
                break
        out.append(rows)
    return out


if __name__ == '__main__':
    bc = load_policy(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\bc_policy.pt')[0]
    w2 = load_policy(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\ppo_work_ck200k.pt')[0]
    for nm, pol, cc in (('ZERO', None, qw), ('BC', bc, None), ('ppo_work@200k', w2, None)):
        rows = prof(pol, cc)[0]
        print("===", nm, "steps", len(rows))
        for (k, h, mg, dx, dz, n) in rows[::max(1, len(rows) // 13)]:
            print("  k%3d t=%.2f h %.3f margin %+.4f dcom x%+.3f z%+.3f n%s" % (k, k / 30, h, mg, dx, dz, n))
        print("  last: k%d margin %+.4f" % (rows[-1][0], rows[-1][2]))
