"""roxy_model.py — доступ к MuJoCo-модели RoxyTrack v3 и конвертация эталона (npz) -> qpos.

Соглашение: world_quat = Armature_world * local_quat[Hips] и parent_world * local_quat[child] (npz, xyzw).
MuJoCo: xquat[body] = parent_world * rest_local * Rx(aX)*Ry(aY)*Rz(aZ) (оси в локальном фрейме тела).
=> D = conj(rest_local) * local_quat(t)  = Rx(aX) Ry(aY) Rz(aZ)   (ровно в этом порядке!)
Для одноосевых (knee/elbow/toe) — угол из кватерниона вокруг aX.
Для 3-осевых: R_e = M^T R(D) M; b=asin(R_e[0,2]); a=atan2(-R_e[1,2],R_e[2,2]); c=atan2(-R_e[0,1],R_e[0,0]).
Углы клипуются в лимиты модели.
"""
import json, os
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
XML = os.path.join(HERE, "roxy_track_v3.xml")
META = os.path.join(HERE, "roxy_track_v3_meta.json")

NAMES = ["Hips", "Spine", "Chest", "Neck", "Head", "Left Shoulder", "Left Arm", "Left Elbow", "Left Hand",
         "Right Shoulder", "Right Arm", "Right Elbow", "Right Hand", "Left leg", "Left Knee", "Left Foot",
         "Left Toe", "Right leg", "Right Knee", "Right Foot", "Right Toe"]


def qmul(a, b):
    ax, ay, az, aw = a[..., 0], a[..., 1], a[..., 2], a[..., 3]
    bx, by, bz, bw = b[..., 0], b[..., 1], b[..., 2], b[..., 3]
    return np.stack([aw * bx + ax * bw + ay * bz - az * by, aw * by - ax * bz + ay * bw + az * bx,
                     aw * bz + ax * by - ay * bx + az * bw, aw * bw - ax * bx - ay * by - az * bz], -1)


def qconj(q):
    return np.stack([-q[..., 0], -q[..., 1], -q[..., 2], q[..., 3]], -1)


def q_to_mat(q):
    x, y, z, w = q[..., 0], q[..., 1], q[..., 2], q[..., 3]
    return np.stack([
        1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w),
        2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w),
        2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)], -1).reshape(q.shape[:-1] + (3, 3))


def mat_to_q(R):
    """3x3 (or (...,3,3)) -> xyzw"""
    R = np.asarray(R)
    if R.ndim == 2:
        return mat_to_q(R[None])[0]
    out = np.zeros(R.shape[:-2] + (4,))
    m00 = R[..., 0, 0]; m11 = R[..., 1, 1]; m22 = R[..., 2, 2]
    tr = m00 + m11 + m22
    for i in range(R.shape[0]):
        r = R[i]; t = tr[i]
        if t > 0:
            s = np.sqrt(t + 1.0) * 2; w = 0.25 * s
            x = (r[2, 1] - r[1, 2]) / s; y = (r[0, 2] - r[2, 0]) / s; z = (r[1, 0] - r[0, 1]) / s
        elif r[0, 0] > r[1, 1] and r[0, 0] > r[2, 2]:
            s = np.sqrt(1.0 + r[0, 0] - r[1, 1] - r[2, 2]) * 2
            w = (r[2, 1] - r[1, 2]) / s; x = 0.25 * s; y = (r[0, 1] + r[1, 0]) / s; z = (r[0, 2] + r[2, 0]) / s
        elif r[1, 1] > r[2, 2]:
            s = np.sqrt(1.0 + r[1, 1] - r[0, 0] - r[2, 2]) * 2
            w = (r[0, 2] - r[2, 0]) / s; x = (r[0, 1] + r[1, 0]) / s; y = 0.25 * s; z = (r[1, 2] + r[2, 1]) / s
        else:
            s = np.sqrt(1.0 + r[2, 2] - r[0, 0] - r[1, 1]) * 2
            w = (r[1, 0] - r[0, 1]) / s; x = (r[0, 2] + r[2, 0]) / s; y = (r[1, 2] + r[2, 1]) / s; z = 0.25 * s
        out[i] = [x, y, z, w]
    out /= np.linalg.norm(out, axis=-1, keepdims=True)
    return out


POS_XML = os.path.join(HERE, "roxy_track_v3_pos.xml")


class Roxy:
    def __init__(self, xml=None):
        import mujoco
        self.mj = mujoco
        self.meta = json.load(open(META, encoding="utf-8"))
        self.m = mujoco.MjModel.from_xml_path(xml or POS_XML)
        self.d = mujoco.MjData(self.m)
        self.rest_local = {n: np.array(self.meta["rest_local_quat_xyzw"][n]) for n in NAMES}
        self.joints = self.meta["joints"]   # order = actuator order
        self.rest_angles = np.zeros(len(self.joints))
        # per-bone axis lists in order
        self.bone_axes = {}
        for j in self.joints:
            self.bone_axes.setdefault(j["bone"], []).append(j)
        self.qadr = np.array([self.m.jnt_qposadr[self.m.joint(j["name"]).id] for j in self.joints])
        self.dadr = np.array([self.m.jnt_dofadr[self.m.joint(j["name"]).id] for j in self.joints])
        self.lo = np.array([j["lo"] for j in self.joints]); self.hi = np.array([j["hi"] for j in self.joints])
        self.nu = len(self.joints)

    # ---------- reference -> angles ----------
    def angles_from_local(self, local_quat):
        """local_quat: (T,21,4) xyzw -> (T,48) hinge angles (clipped)."""
        lq = np.asarray(local_quat, dtype=np.float64)
        T = lq.shape[0]
        A = np.zeros((T, self.nu))
        for b in NAMES[1:]:
            jd = self.bone_axes[b]
            j = NAMES.index(b)
            D = qmul(qconj(np.broadcast_to(self.rest_local[b], (T, 4))), lq[:, j])
            if len(jd) == 1:
                ax = np.array(jd[0]["vec"])
                v = D[:, :3]; w = D[:, 3]
                ang = 2 * np.arctan2(v @ ax, w)
                # нормализуем в (-pi, pi]
                ang = np.where(ang > np.pi, ang - 2 * np.pi, ang)
                ang = np.where(ang <= -np.pi, ang + 2 * np.pi, ang)
                A[:, self._jidx(jd[0])] = -ang if jd[0]['axis'] == 'X' else ang
            else:
                M = np.stack([np.array(x["vec"]) for x in jd], axis=1)   # (3,3) cols
                R = q_to_mat(D)
                Re = np.einsum("ij,tjk,kl->til", M.T, R, M) if False else np.einsum("ji,tjk,kl->til", M, R, M)
                sx = np.clip(Re[:, 0, 2], -1, 1)
                b_ = np.arcsin(sx)
                a_ = np.arctan2(-Re[:, 1, 2], Re[:, 2, 2])
                c_ = np.arctan2(-Re[:, 0, 1], Re[:, 0, 0])
                A[:, self._jidx(jd[0])] = -a_
                A[:, self._jidx(jd[1])] = b_
                A[:, self._jidx(jd[2])] = c_
        return np.clip(A, self.lo, self.hi)

    def _jidx(self, jd):
        return self.joints.index(jd)

    def qpos_from_ref(self, d, frame=0):
        """d: npz / dict-like with local_quat, world_quat, root_pos. Возвращает qpos."""
        q = np.zeros(self.m.nq)
        q[0:3] = d["root_pos"][frame]
        wq = d["world_quat"][frame, 0]   # xyzw
        q[3:7] = [wq[3], wq[0], wq[1], wq[2]]
        q[self.qadr] = self.angles_from_local(d["local_quat"][frame:frame + 1])[0]
        return q

    def qpos_seq(self, d):
        """Весь клип -> (T,55) qpos + (T,48) angles."""
        lq = d["local_quat"]
        T = lq.shape[0]
        A = self.angles_from_local(lq)
        Q = np.zeros((T, self.m.nq))
        Q[:, 0:3] = d["root_pos"]
        w = d["world_quat"][:, 0]
        Q[:, 3:7] = np.stack([w[:, 3], w[:, 0], w[:, 1], w[:, 2]], axis=1)
        Q[:, self.qadr] = A
        return Q, A

    def fk_ref(self, d, max_frames=None):
        """Проверка: qpos из npz -> mj_forward -> сравнение xpos/xquat с npz world_pos/world_quat."""
        Q, A = self.qpos_seq(d)
        T = Q.shape[0]
        if max_frames: T = min(T, max_frames)
        # body ids for NAMES
        bids = [self.m.body(n.replace(" ", "_")).id for n in NAMES]
        pos_err = np.zeros(T); rot_err = np.zeros(T)
        for t in range(T):
            self.d.qpos[:] = Q[t]
            self.mj.mj_forward(self.m, self.d)
            pe = np.linalg.norm(self.d.xpos[bids] - np.asarray(d["world_pos"][t]), axis=1)
            pos_err[t] = pe.max()
            q = self.d.xquat[bids]  # wxyz
            w = np.asarray(d["world_quat"][t])  # xyzw
            dot = np.abs(np.sum(q[:, 1:4] * w[:, 0:3], axis=1) + q[:, 0] * w[:, 3])
            rot_err[t] = np.degrees(2 * np.arccos(np.clip(dot, -1, 1))).max()
        return pos_err, rot_err, A


if __name__ == "__main__":
    import sys
    r = Roxy()
    print("nu", r.nu, "nq", r.m.nq)
    p = sys.argv[1] if len(sys.argv) > 1 else r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\walk1_v3.npz"
    d = np.load(p, allow_pickle=True)
    print("T", len(d["local_quat"]))
    pe, re, A = r.fk_ref(d, max_frames=30)
    print("pos err max %.5f m  rot err max %.3f deg" % (pe.max(), re.max()))
    print("clipped angles:", int((np.abs(A) >= (np.abs(r.lo) + np.abs(r.hi)) / 2 - 1e-9).sum()))
