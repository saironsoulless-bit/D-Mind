"""world_com.py — мировой CoM против опорного полигона (ремонт слепого root-relative com-терма).

Используется в reward C (ppo_idle) и в диагностике. Тот же расчёт, что в balance_work.support_margin.
"""
import numpy as np

MARGIN0 = 0.0925   # запас CoM в рабочей стойке q_rest_work (idle A073 f0), замерено
R_COM_SCALE = 0.0925   # знаменатель r_com = clip(margin/scale,0,1)


def _hull(P):
    P = sorted(set(map(tuple, P)))
    if len(P) < 3:
        return P

    def cross(o, a, b):
        return (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])
    lo = []
    for q in P:
        while len(lo) >= 2 and cross(lo[-2], lo[-1], q) <= 0:
            lo.pop()
        lo.append(q)
    up = []
    for q in reversed(P):
        while len(up) >= 2 and cross(up[-2], up[-1], q) <= 0:
            up.pop()
        up.append(q)
    return lo[:-1] + up[:-1]


def _margin_from_points(com, pts):
    if len(pts) < 2:
        return -0.5
    H = _hull(pts)
    best = 1e9; inside = True
    for i in range(len(H)):
        a = H[i]; b = H[(i + 1) % len(H)]
        ex, ez = b[0] - a[0], b[1] - a[1]; L = np.hypot(ex, ez)
        if L < 1e-9:
            continue
        nx, nz = -ez / L, ex / L
        d = (com[0] - a[0]) * nx + (com[2] - a[1]) * nz
        if d < 0:
            inside = False
        best = min(best, d)
    return float(best if inside else -abs(best))


def support_margin(env):
    """Запас мирового CoM до границы опорного полигона (концы подошвенных капсул в контакте, м)."""
    m = env.m
    ys = env._sole_heights(env.d)
    pts = []
    for i, g in enumerate(env._sole):
        if ys[i] < 0.01:
            c = env.d.geom_xpos[g]; R = env.d.geom_xmat[g].reshape(3, 3)
            ax = R[:, 2] * m.geom_size[g, 1]
            for sgn in (-1, 1):
                pts.append((c[0] + sgn * ax[0], c[2] + sgn * ax[2]))
    return _margin_from_points(env.d.subtree_com[1], pts)


def ref_world_margin(env, t):
    """margin референса на кадре t (та же геометрия, без кэша)."""
    env._ensure_ref()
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
            for sgn in (-1, 1):
                pts.append((c[0] + sgn * ax[0], c[2] + sgn * ax[2]))
    return _margin_from_points(dr.subtree_com[1], pts)


def r_com_world(env, scale=R_COM_SCALE):
    return float(np.clip(support_margin(env) / scale, 0.0, 1.0))


def support_margins(env, contact_th=0.01):
    """Запас мирового CoM до границ опорного полигона по осям: lateral (x) и fore-aft (z).
    ВАЖНО: в этой модели up = y (высота), горизонталь = (x, z); lateral = x, forward = z.
    Возвращает (lat, fwd, xi) или (None, None, None), если опорных точек < 2."""
    m = env.m
    ys = env._sole_heights(env.d)
    pts = []
    for i, g in enumerate(env._sole):
        if ys[i] < contact_th:
            c = env.d.geom_xpos[g]; R = env.d.geom_xmat[g].reshape(3, 3)
            ax = R[:, 2] * m.geom_size[g, 1]
            for sgn in (-1, 1):
                pts.append((c[0] + sgn * ax[0], c[2] + sgn * ax[2]))
    if len(pts) < 2:
        return None, None, None
    pts = np.asarray(pts); com = env.d.subtree_com[1]
    xmin, xmax = pts[:, 0].min(), pts[:, 0].max()
    zmin, zmax = pts[:, 1].min(), pts[:, 1].max()
    lat = float(min(com[0] - xmin, xmax - com[0]))
    fwd = float(min(com[2] - zmin, zmax - com[2]))
    return lat, fwd, float(com[0])


def lateral_margin(env):
    lat, fwd, xi = support_margins(env)
    return lat
