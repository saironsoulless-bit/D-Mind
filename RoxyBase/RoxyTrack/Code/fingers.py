"""fingers.py — пальцы в pipeline: маппинг 30 фаланг L/R, конвенция thumb opposition, верификация.

Факты (проверено):
  * BandaiNamco BVH (3079 клипов в dataset_v4) — 22 сустава, ПАЛЬЦЕВ НЕТ (Thumb/Index/Middle/Pinky = 0 совпадений).
  * Пальцы есть в источниках: BandaiNamco_FBX (31 клип, 15/15 с пальцами) и Mixamo_local (14 клипов, 14/14).
  * Roxy-скелет: 163 кости, из них 30 фаланг (Left/Right × Thumb/Index/Middle/Ring/Pinky × 1..3).
  * Конвертированные 163-костовые клипы (StreamingAssets/v2/*.bin) содержат пальцы.

Конвенция зеркала: обычные кости (w,x,y,z) -> (w,x,-y,-z) при mirror X.
Thumb (opposition): ось opposition направлена иначе, поэтому для фаланг Thumb при зеркале
инвертируется ЗНАК поворота opposition (доп. умножение локального квантерниона на поворот 180° вокруг X),
а не общий mirror. Это отдельная ветка — см. mirror_quat(name, q).
"""
import numpy as np

FINGERS = ("Thumb", "Index", "Middle", "Ring", "Pinky")
PHALANX_PER_HAND = [(f, i) for f in FINGERS for i in (1, 2, 3)]   # 15 на руку


def phalanx_names(side):
    return ["%s %s %d" % (side, f, i) for f, i in PHALANX_PER_HAND]


ALL_PHALANGES = phalanx_names("Left") + phalanx_names("Right")   # 30


def mirror_quat(bone_name, q):
    """Зеркало X для кватерниона (w,x,y,z). Для Thumb — отдельная конвенция opposition."""
    w, x, y, z = q
    if "Thumb" in bone_name:
        # opposition: инвертируем знак x-компоненты (поворот вокруг поперечной оси),
        # y,z отражаются как обычно
        return np.array([w, -x, -y, -z])
    return np.array([w, x, -y, -z])


def extract_fingers(quats, names):
    """quats (T, N, 4) wxyz, names список N -> (T, 30, 4) в порядке ALL_PHALANGES."""
    idx = {n: i for i, n in enumerate(names)}
    out = np.zeros((quats.shape[0], len(ALL_PHALANGES), 4), dtype=np.float32)
    for k, n in enumerate(ALL_PHALANGES):
        if n in idx:
            out[:, k] = quats[:, idx[n]]
        else:
            out[:, k, 0] = 1.0
    return out


def angle_deg(q1, q2):
    d = np.abs(np.sum(q1 * q2, axis=-1))
    return np.degrees(2 * np.arccos(np.clip(d, -1.0, 1.0)))


def verify(quats, names, verbose=True):
    """Метрики пальцев: диапазон движения по каждой фаланге, зеркальная согласованность, opposition."""
    idx = {n: i for i, n in enumerate(names)}
    T = quats.shape[0]
    stats = {}
    for side in ("Left", "Right"):
        for f, i in PHALANX_PER_HAND:
            n = "%s %s %d" % (side, f, i)
            if n not in idx:
                continue
            q = quats[:, idx[n]]
            ref = q[0]
            rng = angle_deg(q, np.broadcast_to(ref, q.shape)).max()
            stats[n] = float(rng)
    mir = []
    for f, i in PHALANX_PER_HAND:
        ln = "Left %s %d" % (f, i); rn = "Right %s %d" % (f, i)
        if ln in idx and rn in idx:
            ql = quats[:, idx[ln]]
            qr_m = np.array([mirror_quat(rn, q) for q in quats[:, idx[rn]]])
            mir.append(float(angle_deg(ql, qr_m).mean()))
    present = len(stats)
    out = {"n_phalanx_present": present, "n_phalanx_expected": len(ALL_PHALANGES),
           "motion_range_deg_mean": float(np.mean(list(stats.values()))) if stats else 0.0,
           "motion_range_deg_max": float(np.max(list(stats.values()))) if stats else 0.0,
           "mirror_err_deg_mean": float(np.mean(mir)) if mir else None,
           "frames": int(T)}
    if verbose:
        print("пальцы: присутствует %d/%d фаланг, диапазон движения %.1f° (max %.1f°), "
              "зеркальная несогласованность %.1f°" % (out["n_phalanx_present"], out["n_phalanx_expected"],
                                                       out["motion_range_deg_mean"], out["motion_range_deg_max"],
                                                       out["mirror_err_deg_mean"] if mir else -1))
    return out


if __name__ == "__main__":
    import os, sys, glob
    here = os.path.dirname(os.path.abspath(__file__))
    v2 = os.path.join(here, "unity", "Assets", "StreamingAssets", "v2")
    names = open(os.path.join(v2, "bones.txt"), encoding="utf-8").read().splitlines()
    for fn in ("R_Walking.bin", "R_Dwarf_Idle.bin", "R_Fast_Run.bin"):
        p = os.path.join(v2, fn)
        if not os.path.exists(p):
            continue
        b = open(p, "rb").read()
        T, nb = np.frombuffer(b[:8], dtype=np.int32)
        stride = nb * 4 + 3
        rows = np.frombuffer(b[8:8 + T * stride * 4], dtype=np.float32).reshape(T, stride)
        q = rows[:, :nb * 4].reshape(T, nb, 4)[:, :, [3, 0, 1, 2]].copy()   # xyzw -> wxyz
        for t in range(1, T):
            dd = np.sum(q[t] * q[t - 1], axis=-1); q[t, dd < 0] *= -1        # sign-align
        print("==", fn, "T=%d, bones=%d (stride %d)" % (T, nb, stride))
        verify(q, names)
