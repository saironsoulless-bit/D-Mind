"""hinge_align.py — 2-dof выравнивание R-фреймов для 1-DOF суставов (локоть/колено/носок).

Для hinge-кости b с родителем p:
    R_c = Fs_c · (Ft_c · Rx(pc))^T ,  F_c = [v, A, v×A]  (A — ось шарнира)
    R_p = Fs_p · (Ft_p · Rx(pa))^T ,  F_p = [v, up, v×up]
    C_x = conj(qsrc_rest_x) · R_x · wq_t_rest_x
Подбор (pc, pa) минимизирует среднюю угловую ошибку приближения локального поворота D(t)
вращением вокруг оси шарнира aX. Roll не меняет столбец v ⇒ направления костей сохраняются.
"""
import numpy as np


def qm(a, b):
    ax, ay, az, aw = a[..., 0], a[..., 1], a[..., 2], a[..., 3]
    bx, by, bz, bw = b[..., 0], b[..., 1], b[..., 2], b[..., 3]
    return np.stack([aw * bx + ax * bw + ay * bz - az * by, aw * by - ax * bz + ay * bw + az * bx,
                     aw * bz + ax * by - ay * bx + az * bw, aw * bw - ax * bx - ay * by - az * bz], -1)


def qc(q):
    return np.stack([-q[..., 0], -q[..., 1], -q[..., 2], q[..., 3]], -1)


def qrot(q, v):
    x, y, z, w = q[..., 0], q[..., 1], q[..., 2], q[..., 3]
    vx, vy, vz = v[..., 0], v[..., 1], v[..., 2]
    ix = w * vx + y * vz - z * vy; iy = w * vy + z * vx - x * vz; iz = w * vz + x * vy - y * vx
    iw = -x * vx - y * vy - z * vz
    return np.stack([ix * w + iw * -x + iy * -z - iz * -y, iy * w + iw * -y + iz * -x - ix * -z,
                     iz * w + iw * -z + ix * -y - iy * -x], -1)


def frame(v, ref):
    v = v / np.linalg.norm(v)
    u = np.asarray(ref, float) - v * np.dot(ref, v)
    if np.linalg.norm(u) < 1e-6:
        u = np.array([1.0, 0, 0]) - v * v[0]
    u = u / np.linalg.norm(u)
    return np.stack([v, u, np.cross(v, u)], axis=1)


def rx(a):
    c, s = np.cos(a), np.sin(a)
    return np.array([[1.0, 0, 0], [0, c, -s], [0, s, c]])


def m2q(R):
    from bvh2roxy_v2 import matrix_to_quat
    return matrix_to_quat(R)


def proj_err(D, aX):
    v = D[..., :3]; w = D[..., 3]
    dotv = v @ aX
    th = 2 * np.arctan2(dotv, w)
    c = np.abs(w * np.cos(th / 2) + dotv * np.sin(th / 2)).clip(-1, 1)
    return float(np.degrees(2 * np.arccos(c)).mean())


def align_hinge(bone, parent, child, aX, rot, lrot, rest_s, idx, mp, wp_t, wq_t, rest_local, sample):
    """Возвращает (Cq_bone, Cq_parent, err_deg, pc_deg, pa_deg)."""
    sc = idx[mp[bone]]; sp = idx[mp[parent]]
    ls = lrot[:, sc]
    d = qm(ls, np.broadcast_to(qc(ls[0]), (len(ls), 4)))
    ang = np.degrees(2 * np.arccos(np.clip(np.abs(d[:, 3]), -1, 1)))
    k = int(np.argmax(ang))
    ax_src_local = d[k, :3] / max(np.linalg.norm(d[k, :3]), 1e-12)
    # ось шарнира в rest-мировых осях источника и цели
    A_s = qrot(rot[0, sc], ax_src_local); A_t = qrot(wq_t[bone], aX)
    v_c_s = rest_s[idx[mp[child]]] - rest_s[sc]; v_c_s /= np.linalg.norm(v_c_s)
    v_c_t = wp_t[child] - wp_t[bone]; v_c_t /= np.linalg.norm(v_c_t)
    v_a_s = rest_s[sc] - rest_s[sp]; v_a_s /= np.linalg.norm(v_a_s)
    v_a_t = wp_t[bone] - wp_t[parent]; v_a_t /= np.linalg.norm(v_a_t)
    Fs_c = np.stack([v_c_s, A_s, np.cross(v_c_s, A_s)], 1)
    Ft_c = np.stack([v_c_t, A_t, np.cross(v_c_t, A_t)], 1)
    Fs_a = frame(v_a_s, np.array([0.0, 1.0, 0.0])); Ft_a = frame(v_a_t, np.array([0.0, 1.0, 0.0]))
    lsub = lrot[sample, sc]; rl = rest_local
    q0c = rot[0, sc]; q0p = rot[0, sp]

    def err(pc, pa):
        Rc = Fs_c @ (Ft_c @ rx(pc)).T
        Ra = Fs_a @ (Ft_a @ rx(pa)).T
        Cc = qm(qm(qc(q0c), m2q(Rc)), wq_t[bone])
        Ca = qm(qm(qc(q0p), m2q(Ra)), wq_t[parent])
        D = qm(qm(qm(qc(rl), qc(Ca)), lsub), Cc)
        return proj_err(D, aX)

    best = (1e9, 0.0, 0.0)
    for pc in np.deg2rad(np.arange(0, 360, 10.0)):
        for pa in np.deg2rad(np.arange(0, 360, 15.0)):
            e = err(pc, pa)
            if e < best[0]: best = (e, pc, pa)
    stepc, stepa = np.deg2rad(10.0), np.deg2rad(15.0)
    for _ in range(4):
        c0, a0 = best[1], best[2]
        for pc in c0 + np.linspace(-stepc, stepc, 5):
            for pa in a0 + np.linspace(-stepa, stepa, 5):
                e = err(pc, pa)
                if e < best[0]: best = (e, pc, pa)
        stepc /= 3.0; stepa /= 3.0
    e, pc, pa = best
    Rc = Fs_c @ (Ft_c @ rx(pc)).T
    Ra = Fs_a @ (Ft_a @ rx(pa)).T
    Cc = qm(qm(qc(q0c), m2q(Rc)), wq_t[bone])
    Ca = qm(qm(qc(q0p), m2q(Ra)), wq_t[parent])
    return Cc, Ca, float(e), float(np.degrees(pc)), float(np.degrees(pa))
