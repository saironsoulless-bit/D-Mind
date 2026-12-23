"""bvh2roxy_v3.py — конвертер BVH -> Roxy v3 (перенос МИРОВОЙ ориентации с T-нормировкой).

    world_tgt_b(t) = q_src_b(t) * inv(q_src_b(rest)) * R_b * q_tgt_rest_b
    local_b(t)     = inv(world_tgt_parent(t)) * world_tgt_b(t)

R_b: ортонормированный поворот, переводящий rest-фрейм кости цели в rest-фрейм кости источника:
    F = [v, u, w], где v — направление на дочернюю кость (rest), u — вспомогательная ось.
    R_b = F_src @ F_tgt^T.
Тогда при rest (q_src(t)=q_src_rest) получается q_tgt_rest (точное совпадение rest),
а движение переносится в мировых осях (не зависит от разницы T-поза/A-поза).

Зеркало X: pos x*=-1, q=(x,y,z,w)->(x,-y,-z,w). Sign alignment до и после ресемплинга.
Никаких qy-хаков и q_from_two-направлений.
"""
import json, math, os, sys
import numpy as np

ROOT = os.path.dirname(os.path.abspath(__file__))
SKEL = os.path.join(os.path.dirname(ROOT), "Data", "roxy_skeleton.json")
NAMES = ["Hips", "Spine", "Chest", "Neck", "Head", "Left Shoulder", "Left Arm", "Left Elbow", "Left Hand",
         "Right Shoulder", "Right Arm", "Right Elbow", "Right Hand", "Left leg", "Left Knee", "Left Foot", "Left Toe",
         "Right leg", "Right Knee", "Right Foot", "Right Toe"]
PARENTS = {"Hips": None, "Spine": "Hips", "Chest": "Spine", "Neck": "Chest", "Head": "Neck",
           "Left Shoulder": "Chest", "Left Arm": "Left Shoulder", "Left Elbow": "Left Arm", "Left Hand": "Left Elbow",
           "Right Shoulder": "Chest", "Right Arm": "Right Shoulder", "Right Elbow": "Right Arm", "Right Hand": "Right Elbow",
           "Left leg": "Hips", "Left Knee": "Left leg", "Left Foot": "Left Knee", "Left Toe": "Left Foot",
           "Right leg": "Hips", "Right Knee": "Right leg", "Right Foot": "Right Knee", "Right Toe": "Right Foot"}
CHILD = {}
for _b in NAMES:
    for _c in NAMES:
        if PARENTS.get(_c) == _b:
            CHILD[_b] = _c
            break

sys.path.insert(0, ROOT)
from bvh2roxy_v2 import MAP, parse_bvh, fk, qmul, qconj, qrot, qnorm

SK = json.load(open(SKEL, encoding="utf-8"))
WQ_T = {n: np.array(SK[n]["worldQuat"], float) for n in NAMES}
WP_T = {n: np.array(SK[n]["worldPos"], float) for n in NAMES}
ARM_W = np.array(SK["Armature"]["worldQuat"], float)


def frame(v, ref):
    v = v / np.linalg.norm(v)
    u = np.array(ref, float)
    u = u - v * np.dot(u, v)
    if np.linalg.norm(u) < 1e-6:
        u = np.array([1.0, 0.0, 0.0]) - v * v[0]
    u = u / np.linalg.norm(u)
    w = np.cross(v, u)
    return np.stack([v, u, w], axis=1)


def rot_rest(b, rest_s, idx, mp, fwd_s=None, fwd_t=None):
    """R_b: переводит rest-фрейм цели в rest-фрейм источника (матрица 3x3)."""
    sb = idx[mp[b]]
    if b == "Hips":
        lat_s = rest_s[idx[mp["Left leg"]]] - rest_s[idx[mp["Right leg"]]]
        lat_t = WP_T["Left leg"] - WP_T["Right leg"]
        # «вверх» таза: первая ненулевая точка цепочки (в CMU LowerBack совпадает с Hips)
        up_s = up_t = None
        for cand in ("Spine", "Chest", "Neck", "Head"):
            vs = rest_s[idx[mp[cand]]] - rest_s[idx[mp["Hips"]]]
            vt = WP_T[cand] - WP_T["Hips"]
            if np.linalg.norm(vs) > 1e-6 and np.linalg.norm(vt) > 1e-6:
                up_s = vs; up_t = vt; break
        if up_s is None:
            return np.eye(3)
        Fs = frame(lat_s, up_s)
        Ft = frame(lat_t, up_t)
        return Fs @ Ft.T
    tc = CHILD.get(b)
    if tc is None:
        # лист (Toe/Hand/Head): направление rest-кости = от родителя к самой кости
        p = PARENTS[b]
        if p is None:
            return np.eye(3)
        vs = rest_s[sb] - rest_s[idx[mp[p]]]
        vt = WP_T[b] - WP_T[p]
    else:
        vs = rest_s[idx[mp[tc]]] - rest_s[sb]
        vt = WP_T[tc] - WP_T[b]
    # вырожденный сегмент (совпавшие rest-позиции, встречается в CMU T-позе): идём дальше по цепочке
    while np.linalg.norm(vs) < 1e-6 and CHILD.get(tc) is not None:
        tc = CHILD[tc]
        vs = rest_s[idx[mp[tc]]] - rest_s[sb]
        vt = WP_T[tc] - WP_T[b]
    if np.linalg.norm(vs) < 1e-6 or np.linalg.norm(vt) < 1e-6:
        return np.eye(3)
    up_w = np.array([0.0, 1.0, 0.0])
    # невертикальные кости (руки, ноги, стопы) — как раньше, up;
    # вертикальные (spine/торс) — «вперёд из таза», иначе yaw rest-фрейма теряется (100STYLE)
    ref_s = up_w if abs(vs[1] / np.linalg.norm(vs)) < 0.7 else (fwd_s if fwd_s is not None else np.array([0.0, 0.0, 1.0]))
    ref_t = up_w if abs(vt[1] / np.linalg.norm(vt)) < 0.7 else (fwd_t if fwd_t is not None else np.array([0.0, 0.0, 1.0]))
    return frame(vs, ref_s) @ frame(vt, ref_t).T


def mat2quat(R):
    t = np.trace(R)
    if t > 0:
        s = math.sqrt(t + 1.0) * 2; w = 0.25 * s
        x = (R[2, 1] - R[1, 2]) / s; y = (R[0, 2] - R[2, 0]) / s; z = (R[1, 0] - R[0, 1]) / s
    elif R[0, 0] > R[1, 1] and R[0, 0] > R[2, 2]:
        s = math.sqrt(1.0 + R[0, 0] - R[1, 1] - R[2, 2]) * 2
        w = (R[2, 1] - R[1, 2]) / s; x = 0.25 * s; y = (R[0, 1] + R[1, 0]) / s; z = (R[0, 2] + R[2, 0]) / s
    elif R[1, 1] > R[2, 2]:
        s = math.sqrt(1.0 + R[1, 1] - R[0, 0] - R[2, 2]) * 2
        w = (R[0, 2] - R[2, 0]) / s; x = (R[0, 1] + R[1, 0]) / s; y = 0.25 * s; z = (R[1, 2] + R[2, 1]) / s
    else:
        s = math.sqrt(1.0 + R[2, 2] - R[0, 0] - R[1, 1]) * 2
        w = (R[1, 0] - R[0, 1]) / s; x = (R[0, 2] + R[2, 0]) / s; y = (R[1, 2] + R[2, 1]) / s; z = 0.25 * s
    q = np.array([x, y, z, w]); return q / np.linalg.norm(q)


def retarget_bvh_v3(bvh_path, dataset, max_frames=None, fps_out=30.0):
    m = parse_bvh(bvh_path, max_frames=max_frames)
    pos, rot, lrot = fk(m)
    pos = pos.copy(); pos[..., 0] *= -1
    rot = rot.copy(); rot[..., 1] *= -1; rot[..., 2] *= -1
    idx = {n: i for i, n in enumerate(m["joints"])}
    mp = MAP[dataset]
    T = m["n_frames"]; FPS = m["fps"]
    # T-pose prefix trim: пока обе руки горизонтальны (|elev|<20°), это ещё не движение
    def _elev(f):
        a = pos[f, idx[mp["Left Elbow"]]] - pos[f, idx[mp["Left Arm"]]]
        b = pos[f, idx[mp["Right Elbow"]]] - pos[f, idx[mp["Right Arm"]]]
        a = a / max(np.linalg.norm(a), 1e-9); b = b / max(np.linalg.norm(b), 1e-9)
        return np.degrees(np.arcsin(np.clip(-0.5 * (a[1] + b[1]), -1, 1)))
    k0 = 0
    while k0 < T and abs(_elev(k0)) < 20: k0 += 1
    if k0 >= T: k0 = 0
    if k0 > 0:
        pos = pos[k0:]; rot = rot[k0:]; T = T - k0
    rest_s = pos[0].copy()
    # направление «вперёд» rest-позы из таза: cross(up, left-right). Даёт yaw rest-фрейма (для 100STYLE важно)
    def _fwd(lat, up):
        f = np.cross(up, lat); n = np.linalg.norm(f)
        return f / n if n > 1e-9 else np.array([0.0, 0.0, 1.0])
    def _up_src():
        for cand in ("Spine", "Chest", "Neck", "Head"):
            v = rest_s[idx[mp[cand]]] - rest_s[idx[mp["Hips"]]]
            if np.linalg.norm(v) > 1e-6: return v
        return np.array([0.0, 1.0, 0.0])
    fwd_s = _fwd(rest_s[idx[mp["Left leg"]]] - rest_s[idx[mp["Right leg"]]], _up_src())
    fwd_t = _fwd(WP_T["Left leg"] - WP_T["Right leg"], WP_T["Chest"] - WP_T["Hips"])
    # R_b и константа C_b = inv(q_src_rest) * R_b * q_tgt_rest
    Cq = {}
    for b in NAMES:
        sb = idx[mp[b]]
        R = rot_rest(b, rest_s, idx, mp, fwd_s, fwd_t)
        Rq = mat2quat(R)
        Cq[b] = qmul(qmul(qconj(rot[0, sb]), Rq), WQ_T[b])
    wq = {}
    for b in NAMES:
        wq[b] = qmul(rot[:, idx[mp[b]]], np.broadcast_to(Cq[b], (T, 4)))
    # --- normalizация стопы: подошва в rest/медиане смотрит вниз (убирает per-dataset pitch-оффсет)
    if True:
        _down = np.array([0.0, -1.0, 0.0])
        for _fb in ("Left Foot", "Right Foot"):
            _q = wq[_fb]; _D = qmul(_q, np.broadcast_to(qconj(WQ_T[_fb]), (T, 4)))
            _n = qrot(_D, np.broadcast_to(_down, (T, 3)))
            _nm = _n.mean(axis=0); _nm /= max(np.linalg.norm(_nm), 1e-9)
            _ax = np.cross(_nm, _down); _sn = np.linalg.norm(_ax)
            if _sn > 1e-9:
                _ax /= _sn; _ang = np.arctan2(_sn, float(_nm @ _down))
                _S = np.r_[_ax * np.sin(_ang / 2), np.cos(_ang / 2)]
                wq[_fb] = qmul(np.broadcast_to(_S, (T, 4)), _q)
                pass
    # локальные для цепочки Армматура->Hips->...
    local = np.zeros((T, 21, 4))
    for j, b in enumerate(NAMES):
        p = PARENTS[b]
        if p is None:
            local[:, j] = qmul(qconj(np.broadcast_to(ARM_W, (T, 4))), wq[b])
        else:
            local[:, j] = qmul(qconj(wq[p]), wq[b])
    # sign alignment до ресемплинга
    for j in range(21):
        for t in range(1, T):
            if np.dot(local[t, j], local[t - 1, j]) < 0: local[t, j] = -local[t, j]
    # root position
    s_h = pos[:, idx[mp["Hips"]]]
    feet = [idx[mp[f]] for f in ["Left Foot", "Right Foot", "Left Toe", "Right Toe"]]
    feet_y = np.min(np.stack([pos[:, i][:, 1] for i in feet], axis=1), axis=1)
    src_hip_rel = s_h[:, 1] - feet_y
    roxy_hip_h = WP_T["Hips"][1] - min(WP_T["Left Foot"][1], WP_T["Left Toe"][1])
    scale = roxy_hip_h / max(1e-6, float(np.median(src_hip_rel)))
    root = np.zeros((T, 3))
    root[:, 0] = (s_h[:, 0] - s_h[0, 0]) * scale + WP_T["Hips"][0]
    root[:, 2] = (s_h[:, 2] - s_h[0, 2]) * scale + WP_T["Hips"][2]
    root[:, 1] = (s_h[:, 1] - feet_y) * scale + min(WP_T["Left Foot"][1], WP_T["Left Toe"][1])
    # ресемплинг
    if fps_out and FPS and abs(FPS - fps_out) > 1e-3:
        new_t = np.arange(0, T / FPS, 1.0 / fps_out); i2 = np.clip(np.round(new_t * FPS).astype(int), 0, T - 1)
        local = local[i2]; root = root[i2]; T = len(i2)
        for j in range(21):
            for t in range(1, T):
                if np.dot(local[t, j], local[t - 1, j]) < 0: local[t, j] = -local[t, j]
    # world = Armature * local (Hips) и parent*local (дети)
    wq_out = np.zeros((T, 21, 4))
    for j, b in enumerate(NAMES):
        p = PARENTS[b]
        wq_out[:, j] = qmul(np.broadcast_to(ARM_W, (T, 4)), local[:, j]) if p is None else qmul(wq_out[:, NAMES.index(p)], local[:, j])
    wpos_out = np.zeros((T, 21, 3)); wpos_out[:, 0] = root
    for j, b in enumerate(NAMES):
        p = PARENTS[b]
        if p is None: continue
        pi = NAMES.index(p)
        delta = qmul(wq_out[:, pi], np.broadcast_to(qconj(WQ_T[p]), (T, 4)))
        wpos_out[:, j] = wpos_out[:, pi] + qrot(delta, np.broadcast_to(WP_T[b] - WP_T[p], (T, 3)))
    return {"names": NAMES, "local_quat": local.astype(np.float32), "root_pos": root.astype(np.float32),
            "world_quat": wq_out.astype(np.float32), "world_pos": wpos_out.astype(np.float32),
            "fps": float(fps_out or FPS), "frames": T, "scale": float(scale), "src_fps": float(FPS) if FPS else 0.0}


if __name__ == "__main__":
    p = sys.argv[1] if len(sys.argv) > 1 else r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\raw\lafan1\lafan1\walk1_subject1.bvh"
    ds = sys.argv[2] if len(sys.argv) > 2 else "LAFAN1"
    r = retarget_bvh_v3(p, ds, max_frames=900, fps_out=30.0)
    n = r["names"]; wq = r["world_quat"].astype(float); T = r["frames"]
    def tw(b):
        q = qmul(wq[:, n.index(b)], np.broadcast_to(qconj(wq[0:1, n.index(b)]), (T, 4)))
        return np.degrees(np.unwrap(2 * np.arctan2(q[:, 1], q[:, 3])))
    for b in ["Hips", "Spine", "Left leg", "Left Foot", "Left Hand"]:
        y = tw(b); print(b, "delta-yaw span", round(float(y.max() - y.min()), 1))
    print("T", T)
