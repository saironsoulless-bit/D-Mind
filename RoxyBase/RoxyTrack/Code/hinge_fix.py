"""hinge_fix.py — эксперимент: hinge-фреймы для 1-DOF суставов + подбор roll родителя.

Проверяем на walk1 критерии: ось локтя↔шарнир, ориентация локтя, направление предплечья, колено.
"""
import numpy as np, json

NAMES = ["Hips", "Spine", "Chest", "Neck", "Head", "Left Shoulder", "Left Arm", "Left Elbow", "Left Hand",
         "Right Shoulder", "Right Arm", "Right Elbow", "Right Hand", "Left leg", "Left Knee", "Left Foot",
         "Left Toe", "Right leg", "Right Knee", "Right Foot", "Right Toe"]
PAR = {"Hips": None, "Spine": "Hips", "Chest": "Spine", "Neck": "Chest", "Head": "Neck",
       "Left Shoulder": "Chest", "Left Arm": "Left Shoulder", "Left Elbow": "Left Arm", "Left Hand": "Left Elbow",
       "Right Shoulder": "Chest", "Right Arm": "Right Shoulder", "Right Elbow": "Right Arm", "Right Hand": "Right Elbow",
       "Left leg": "Hips", "Left Knee": "Left leg", "Left Foot": "Left Knee", "Left Toe": "Left Foot",
       "Right leg": "Hips", "Right Knee": "Right leg", "Right Foot": "Right Knee", "Right Toe": "Right Foot"}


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
    u /= np.linalg.norm(u)
    return np.stack([v, u, np.cross(v, u)], axis=1)


def m2q(R):
    t = np.trace(R)
    if t > 0:
        s = np.sqrt(t + 1.0) * 2; w = 0.25 * s
        x = (R[2, 1] - R[1, 2]) / s; y = (R[0, 2] - R[2, 0]) / s; z = (R[1, 0] - R[0, 1]) / s
    elif R[0, 0] > R[1, 1] and R[0, 0] > R[2, 2]:
        s = np.sqrt(1.0 + R[0, 0] - R[1, 1] - R[2, 2]) * 2
        w = (R[2, 1] - R[1, 2]) / s; x = 0.25 * s; y = (R[0, 1] + R[1, 0]) / s; z = (R[0, 2] + R[2, 0]) / s
    elif R[1, 1] > R[2, 2]:
        s = np.sqrt(1.0 + R[1, 1] - R[0, 0] - R[2, 2]) * 2
        w = (R[0, 2] - R[2, 0]) / s; x = (R[0, 1] + R[1, 0]) / s; y = 0.25 * s; z = (R[1, 2] + R[2, 1]) / s
    else:
        s = np.sqrt(1.0 + R[2, 2] - R[0, 0] - R[1, 1]) * 2
        w = (R[1, 0] - R[0, 1]) / s; x = (R[0, 2] + R[2, 0]) / s; y = (R[1, 2] + R[2, 1]) / s; z = 0.25 * s
    q = np.array([x, y, z, w]); return q / np.linalg.norm(q)


def ang_between(q, ax):
    """угол между осью поворота q и вектором ax (0..90)"""
    v = q[..., :3]; n = np.linalg.norm(v, axis=-1)
    v = v / np.maximum(n, 1e-12)[..., None]
    return np.degrees(np.arccos(np.clip(np.abs(v @ ax), 0, 1)))


def run_experiment():
    import sys
    sys.path.insert(0, r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code")
    import bvh2roxy_v2 as B
    from roxy_model import Roxy
    r = Roxy()
    sk = json.load(open(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\roxy_skeleton.json", encoding="utf-8"))
    m = B.parse_bvh(r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\raw\lafan1\lafan1\walk1_subject1.bvh", max_frames=900)
    pos, rot, lrot = B.fk(m); idx = {n: i for i, n in enumerate(m['joints'])}
    pos = pos.copy(); pos[..., 0] *= -1; rot = rot.copy(); rot[..., 1] *= -1; rot[..., 2] *= -1
    k0 = 75
    mp = B.MAP["LAFAN1"]
    for bone, srcname, parent_src in (("Left Elbow", "LeftForeArm", "LeftArm"), ("Left Knee", "LeftLeg", "LeftUpLeg")):
        j = NAMES.index(bone)
        aX = np.array([x for x in r.joints if x['bone'] == bone][0]['vec'])
        sc = idx[srcname]; sp = idx[parent_src]
        # source hinge axis (local in source child frame) from delta at a bent frame
        d0 = B.qmul(lrot[150, sc], B.qconj(lrot[0, sc])); axs = d0[:3] / np.linalg.norm(d0[:3])
        A_s = qrot(rot[0, sc], axs); A_t = qrot(np.array(sk[bone]["worldQuat"]), aX)
        vs = pos[0, idx[mp[bone]]] - pos[0, idx[mp[parent_src]]] if False else None
        # direction of the hinge bone (to its child) in rest
        child = {"Left Elbow": "Left Hand", "Left Knee": "Left Foot"}[bone]
        csrc = idx[mp[child]] if mp[child] in idx else None
        if csrc is None: csrc = idx[B.MAP["LAFAN1"][child]] if B.MAP["LAFAN1"].get(child) in idx else None
        print("bone", bone, "child src", child)
        vs_v = pos[0, idx[mp[child]]] - pos[0, idx[mp[bone]]]; vs_v /= np.linalg.norm(vs_v)
        vt_v = np.array(sk[child]["worldPos"]) - np.array(sk[bone]["worldPos"]); vt_v /= np.linalg.norm(vt_v)
        # try hinge frame R_c with both signs
        for sgn in (1.0, -1.0):
            Fs = np.stack([vs_v, sgn * A_s, np.cross(vs_v, sgn * A_s)], 1)
            Ft = np.stack([vt_v, A_t, np.cross(vt_v, A_t)], 1)
            R = Fs @ Ft.T
            C = qm(qm(qc(rot[0, sc]), m2q(R)), np.array(sk[bone]["worldQuat"]))
            wq = qm(rot[:, sc], C)          # world quats of the bone (frames k0.. per frame index = src frame)
            # local relative to parent's ORIGINAL world (up-ref transfer) -> we only fix the bone's own roll here
            print("  sgn", sgn, "C angle", np.degrees(2 * np.arccos(np.clip(abs(C[3]), -1, 1))))
            break
if __name__ == "__main__":
    run_experiment()
