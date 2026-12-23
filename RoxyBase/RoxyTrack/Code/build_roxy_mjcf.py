"""build_roxy_mjcf.py — MuJoCo-модель RoxyTrack v3 (21 тело, 54 DOF, 48 hinge/приводов).

Источники: Data/roxy_skeleton.json (rest worldPos/worldQuat), Data/roxy_colliders.json (подошвы),
Anatomy_RAN30/inventory.json (массы, оси, старые лимиты).
Лимиты — расширенные (решение пользователя 2026-12-22):
  Shoulder ±45/40/40, Arm ±150/150/150, Foot ±25/50/35, Spine/Chest ±30/45/45, Neck/Head ±45/60/60,
  Elbow [-137,0], Knee [-131,0]; Hand, Toe, hip — старые из сцены.
Оси: aX = primary axis, aY = secondary (ортогонализован), aZ = aX × aY (3x3 M=[aX aY aZ]).
Cinema: MuJoCo xquat(body) = rest_local * Rx(aX) * Ry(aY) * Rz(aZ)  (проверено эмпирически).
Стопы: капсулы пятка→носок (2 полосы на стопу, радиус 0.03, нижняя точка y=0 в rest) + капсула носка.
Коллизии: только пол (plane y=0) ↔ подошвы/носки. Остальные геомы — визуальные (contype=0).
"""
import json, math, os, sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
DATA = os.path.join(ROOT, "Data")
INV = os.path.join(os.path.dirname(os.path.dirname(ROOT)), "Anatomy_RAN30", "inventory.json")

NAMES = ["Hips", "Spine", "Chest", "Neck", "Head", "Left Shoulder", "Left Arm", "Left Elbow", "Left Hand",
         "Right Shoulder", "Right Arm", "Right Elbow", "Right Hand", "Left leg", "Left Knee", "Left Foot",
         "Left Toe", "Right leg", "Right Knee", "Right Foot", "Right Toe"]
PARENTS = {"Hips": None, "Spine": "Hips", "Chest": "Spine", "Neck": "Chest", "Head": "Neck",
           "Left Shoulder": "Chest", "Left Arm": "Left Shoulder", "Left Elbow": "Left Arm", "Left Hand": "Left Elbow",
           "Right Shoulder": "Chest", "Right Arm": "Right Shoulder", "Right Elbow": "Right Arm", "Right Hand": "Right Elbow",
           "Left leg": "Hips", "Left Knee": "Left leg", "Left Foot": "Left Knee", "Left Toe": "Left Foot",
           "Right leg": "Hips", "Right Knee": "Right leg", "Right Foot": "Right Knee", "Right Toe": "Right Foot"}
DESC = {"Left leg": ("leg", "L"), "Left Knee": ("knee", "L"), "Left Foot": ("ankle", "L"), "Left Toe": ("toe", "L"),
        "Right leg": ("leg", "R"), "Right Knee": ("knee", "R"), "Right Foot": ("ankle", "R"), "Right Toe": ("toe", "R"),
        "Spine": ("torso", "C"), "Chest": ("torso", "C"), "Neck": ("neck", "C"), "Head": ("neck", "C"),
        "Left Shoulder": ("shoulder", "L"), "Left Arm": ("arm", "L"), "Left Elbow": ("elbow", "L"), "Left Hand": ("wrist", "L"),
        "Right Shoulder": ("shoulder", "R"), "Right Arm": ("arm", "R"), "Right Elbow": ("elbow", "R"), "Right Hand": ("wrist", "R")}

# расширенные лимиты (deg): X: (lo,hi), Y: sym, Z: sym; иначе из inventory
EXT = {"Spine": (30, 45, 45), "Chest": (30, 45, 45), "Neck": (45, 60, 60), "Head": (45, 60, 60),
       "Left Shoulder": (45, 40, 40), "Right Shoulder": (45, 40, 40),
       "Left Arm": (150, 150, 150), "Right Arm": (150, 150, 150),
       "Left Foot": (25, 50, 35), "Right Foot": (25, 50, 35)}

MAXFORCE = {"leg": 750, "knee": 450, "ankle": 250, "toe": 60, "torso": 350, "neck": 150,
            "arm": 90, "shoulder": 90, "elbow": 60, "wrist": 30}


def _n(v):
    v = np.asarray(v, float); return v / np.linalg.norm(v)


def qmul(a, b):  # xyzw
    ax, ay, az, aw = a[..., 0], a[..., 1], a[..., 2], a[..., 3]
    bx, by, bz, bw = b[..., 0], b[..., 1], b[..., 2], b[..., 3]
    return np.stack([aw * bx + ax * bw + ay * bz - az * by, aw * by - ax * bz + ay * bw + az * bx,
                     aw * bz + ax * by - ay * bx + az * bw, aw * bw - ax * bx - ay * by - az * bz], -1)


def qconj(q):
    return np.stack([-q[..., 0], -q[..., 1], -q[..., 2], q[..., 3]], -1)


def qrot(q, v):
    x, y, z, w = q[..., 0], q[..., 1], q[..., 2], q[..., 3]
    vx, vy, vz = v[..., 0], v[..., 1], v[..., 2]
    ix = w * vx + y * vz - z * vy; iy = w * vy + z * vx - x * vz; iz = w * vz + x * vy - y * vx
    iw = -x * vx - y * vy - z * vz
    return np.stack([ix * w + iw * -x + iy * -z - iz * -y, iy * w + iw * -y + iz * -x - ix * -z,
                     iz * w + iw * -z + ix * -y - iy * -x], -1)


def q_to_mat(q):  # xyzw -> 3x3
    x, y, z, w = q
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                     [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                     [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


def mat_to_q(R):
    tr = np.trace(R)
    if tr > 0:
        s = math.sqrt(tr + 1.0) * 2; w = 0.25 * s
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


def build():
    sk = json.load(open(os.path.join(DATA, "roxy_skeleton.json"), encoding="utf-8"))
    inv = json.load(open(INV, encoding="utf-8"))
    rows = {r["name"]: r for r in inv["rows"]}
    wpos = {n: np.array(sk[n]["worldPos"], float) for n in NAMES}
    wq = {n: np.array(sk[n]["worldQuat"], float) for n in NAMES}   # xyzw
    arm_w = np.array(sk["Armature"]["worldQuat"], float)

    # rest local
    loc_q = {}; loc_p = {}
    for n in NAMES:
        p = PARENTS[n]
        if p is None:
            loc_q[n] = qmul(qconj(arm_w), wq[n]); loc_p[n] = wpos[n]
        else:
            loc_q[n] = qmul(qconj(wq[p]), wq[n]); loc_p[n] = qrot(qconj(wq[p]), wpos[n] - wpos[p])

    # joints: per bone list of (axis_label, vec, lo_deg, hi_deg)
    jd = {}
    for n in NAMES:
        if n == "Hips":
            continue
        j = rows[n]["joint"]
        a = _n(np.array(j["axis"], float))
        b = np.array(j["secondaryAxis"], float); b = _n(b - a * np.dot(a, b))
        c = np.cross(a, b)
        xl = j.get("xLimits") or [-90, 90]
        axes = []
        xm = j.get("xMotion", 1); ym = j.get("yMotion", 0); zm = j.get("zMotion", 0)
        ext = EXT.get(n)
        if xm:
            lo, hi = float(xl[0]), float(xl[1])
            if ext: lo, hi = -ext[0], ext[0]
            axes.append(("X", a, lo, hi))
        if ym:
            lim = float(j.get("yLimit") or 0) or 90
            if ext: lim = ext[1]
            axes.append(("Y", b, -lim, lim))
        if zm:
            lim = float(j.get("zLimit") or 0) or 90
            if ext: lim = ext[2]
            axes.append(("Z", c, -lim, lim))
        jd[n] = axes

    # inertia: rod along main child
    child = {}
    for n in NAMES:
        for c in NAMES:
            if PARENTS.get(c) == n: child[n] = c; break
    _mi = {}
    try:
        _mi = json.load(open(os.path.join(HERE, "mesh_inertia_21.json"), encoding="utf-8"))["bones"]
    except Exception:
        _mi = {}

    def inertia(n):
        if n in _mi:
            mm = _mi[n]; I = np.array(mm["inertia"], float); c = np.array(mm["com"], float)
            return float(mm["mass"]), I, c
        m = float(rows[n]["mass"])
        c = child.get(n)
        if c is not None:
            L = float(np.linalg.norm(wpos[c] - wpos[n]))
        else:
            L = 0.0
        if L < 0.02:
            # zero-length segment: use next chain point (e.g. Hips->Spine->Chest) or default
            cc = child.get(c) if c else None
            if cc is not None: L = float(np.linalg.norm(wpos[cc] - wpos[n]))
        if L < 0.02: L = 0.10
        r = max(0.03, 0.22 * L)
        Ia = 0.5 * m * r * r
        Ip = m * (L * L / 12.0 + r * r / 4.0)
        if c is not None:
            u = qrot(qconj(wq[n]), wpos[c] - wpos[n])
        else:
            u = np.array([1.0, 0, 0])
        if np.linalg.norm(u) < 1e-6: u = np.array([1.0, 0, 0])
        u = u / np.linalg.norm(u)
        T = Ip * np.eye(3) + (Ia - Ip) * np.outer(u, u)
        cen = u * (L * 0.5)   # ЦМ в середине сегмента (а не в суставе)
        return m, T, cen

    # sole capsules: from colliders of feet (spheres) -> world rectangle, convert to local
    col = json.load(open(os.path.join(DATA, "roxy_colliders.json"), encoding="utf-8"))
    S = 29.2734
    sole = {}  # bone -> list of (fromto local (6 floats), radius)
    for side, foot in (("Left", "Left Foot"), ("Right", "Right Foot")):
        cs = col[foot]
        cen = np.array([x["center"] for x in cs]) * S
        w = np.array([wpos[foot] + qrot(wq[foot], e) for e in cen])
        rad = float(cs[0]["radius"]) * S
        xmin, xmax = w[:, 0].min(), w[:, 0].max()
        zmin, zmax = w[:, 2].min(), w[:, 2].max()
        ycen = float(w[:, 1].mean())
        # 2 strips along z (heel->ball): x at 25% and 75% of foot width
        xs = [xmin + 0.25 * (xmax - xmin), xmin + 0.75 * (xmax - xmin)]
        segs = []
        for x in xs:
            a = np.array([x, ycen, zmin + rad]); b = np.array([x, ycen, zmax - rad * 0.2])
            al = qrot(qconj(wq[foot]), a - wpos[foot]); bl = qrot(qconj(wq[foot]), b - wpos[foot])
            segs.append((al, bl, rad))
        sole[foot] = segs
        # toe capsule: from toe collider (local capsule along Y)
        tc = col[side + " Toe"][0]
        c0 = np.array(tc["center"]) * S; hgt = float(tc["height"]) * S; rr = float(tc["radius"]) * S
        d = np.zeros(3); d[int(tc["direction"])] = 1.0
        a = c0 - d * (hgt / 2); b = c0 + d * (hgt / 2)
        # drop so that bottom is at floor at rest
        bottom = (wpos[side + " Toe"] + qrot(wq[side + " Toe"], (a + b) / 2))[1] - rr
        shift = -bottom   # опустить капсулу носка в плоскость подошвы (низ = 0)
        aw = wpos[side + " Toe"] + qrot(wq[side + " Toe"], a) + np.array([0, shift, 0])
        bw = wpos[side + " Toe"] + qrot(wq[side + " Toe"], b) + np.array([0, shift, 0])
        al = qrot(qconj(wq[side + " Toe"]), aw - wpos[side + " Toe"]); bl = qrot(qconj(wq[side + " Toe"]), bw - wpos[side + " Toe"])
        sole[side + " Toe"] = [(al, bl, rr)]
        print("toe", side, "shift world y", round(shift, 4), "capsule local", np.round(al, 3), np.round(bl, 3))

    # -------- XML --------
    lines = []
    a = lines.append
    a('<mujoco model="roxy_track_v3">')
    a('  <compiler angle="radian" autolimits="false"/>')
    a('  <option timestep="0.004" gravity="0 -9.81 0" integrator="implicitfast" cone="pyramidal" iterations="20" ls_iterations="10"/>')
    a('  <default>')
    a('    <geom contype="0" conaffinity="0" mass="0" group="1" density="0"/>')
    a('    <joint type="hinge" armature="0.1" damping="0.0"/>')
    a('  </default>')
    a('  <worldbody>')
    a('    <geom name="floor" type="plane" size="200 200 0.1" pos="0 0 0" quat="0.70710678 -0.70710678 0 0" contype="1" conaffinity="1" friction="0.8 0.02 0.001" group="0"/>')
    a('    <light pos="0 3 2" dir="0 -1 -0.5" diffuse="0.6 0.6 0.6"/>')

    def emit(bone, ind):
        p = PARENTS[bone]
        q = loc_q[bone]; wxyz = [q[3], q[0], q[1], q[2]]
        pos = loc_p[bone]
        tag = bone.replace(" ", "_")
        if p is None:
            a('%s<body name="%s" pos="%.6f %.6f %.6f" quat="%.6f %.6f %.6f %.6f">' % (ind, tag, pos[0], pos[1], pos[2], wxyz[0], wxyz[1], wxyz[2], wxyz[3]))
            a('%s  <freejoint name="root"/>' % ind)
        else:
            a('%s<body name="%s" pos="%.6f %.6f %.6f" quat="%.6f %.6f %.6f %.6f">' % (ind, tag, pos[0], pos[1], pos[2], wxyz[0], wxyz[1], wxyz[2], wxyz[3]))
        m, T, cen = inertia(bone)
        a('%s  <inertial pos="%.6f %.6f %.6f" mass="%.6f" fullinertia="%.6e %.6e %.6e %.6e %.6e %.6e"/>' % (
            ind, cen[0], cen[1], cen[2], m, T[0, 0], T[1, 1], T[2, 2], T[0, 1], T[0, 2], T[1, 2]))
        for (lab, ax, lo, hi) in jd.get(bone, []):
            a('%s  <joint name="%s_%s" type="hinge" axis="%.6f %.6f %.6f" range="%.6f %.6f" limited="true"/>' % (
                ind, tag, lab, -ax[0] if lab == "X" else ax[0], -ax[1] if lab == "X" else ax[1], -ax[2] if lab == "X" else ax[2], math.radians(lo), math.radians(hi)))
        if bone in sole:
            for _k, (al, bl, r) in enumerate(sole[bone]):
                a('%s  <geom name="sole_%s_%d" type="capsule" fromto="%.5f %.5f %.5f %.5f %.5f %.5f" size="%.5f" contype="2" conaffinity="1" friction="0.9 0.02 0.001"/>' % (
                    ind, tag, _k, al[0], al[1], al[2], bl[0], bl[1], bl[2], r))
        for c in [x for x in NAMES if PARENTS.get(x) == bone]:
            emit_child(c, ind + "  ")
        a('%s</body>' % ind)
        return

    # we need recursive emit in correct nesting order

    def emit_child(bone, ind):
        p = PARENTS[bone]
        q = loc_q[bone]; wxyz = [q[3], q[0], q[1], q[2]]
        pos = loc_p[bone]
        tag = bone.replace(" ", "_")
        a('%s<body name="%s" pos="%.6f %.6f %.6f" quat="%.6f %.6f %.6f %.6f">' % (ind, tag, pos[0], pos[1], pos[2], wxyz[0], wxyz[1], wxyz[2], wxyz[3]))
        m, T, cen = inertia(bone)
        a('%s  <inertial pos="%.6f %.6f %.6f" mass="%.6f" fullinertia="%.6e %.6e %.6e %.6e %.6e %.6e"/>' % (
            ind, cen[0], cen[1], cen[2], m, T[0, 0], T[1, 1], T[2, 2], T[0, 1], T[0, 2], T[1, 2]))
        for (lab, ax, lo, hi) in jd.get(bone, []):
            a('%s  <joint name="%s_%s" type="hinge" axis="%.6f %.6f %.6f" range="%.6f %.6f" limited="true"/>' % (
                ind, tag, lab, -ax[0] if lab == "X" else ax[0], -ax[1] if lab == "X" else ax[1], -ax[2] if lab == "X" else ax[2], math.radians(lo), math.radians(hi)))
        if bone in sole:
            for _k, (al, bl, r) in enumerate(sole[bone]):
                a('%s  <geom name="sole_%s_%d" type="capsule" fromto="%.5f %.5f %.5f %.5f %.5f %.5f" size="%.5f" contype="2" conaffinity="1" friction="0.9 0.02 0.001"/>' % (
                    ind, tag, _k, al[0], al[1], al[2], bl[0], bl[1], bl[2], r))
        for c in [x for x in NAMES if PARENTS.get(x) == bone]:
            emit_child(c, ind + "  ")
        a('%s</body>' % ind)

    # root body Hips: free joint qpos is absolute -> rest = world pos/quat
    q = wq["Hips"]; wxyz = [q[3], q[0], q[1], q[2]]; pos = wpos["Hips"]
    a('    <body name="Hips" pos="%.6f %.6f %.6f" quat="%.6f %.6f %.6f %.6f">' % (pos[0], pos[1], pos[2], wxyz[0], wxyz[1], wxyz[2], wxyz[3]))
    a('      <freejoint name="root"/>')
    m, T, cen = inertia("Hips")
    a('      <inertial pos="%.6f %.6f %.6f" mass="%.6f" fullinertia="%.6e %.6e %.6e %.6e %.6e %.6e"/>' % (cen[0], cen[1], cen[2], m, T[0, 0], T[1, 1], T[2, 2], T[0, 1], T[0, 2], T[1, 2]))
    for c in [x for x in NAMES if PARENTS.get(x) == "Hips"]:
        emit_child(c, "      ")
    a('    </body>')
    a('  </worldbody>')
    a('  <actuator>')
    # actuators in order of joints (bone order by NAMES, axis X,Y,Z)
    a_list = []
    for n in NAMES:
        for (lab, ax, lo, hi) in jd.get(n, []):
            grp = DESC.get(n, ("torso", "C"))[0]
            mf = MAXFORCE.get(grp, 200)
            a_list.append((n.replace(" ", "_") + "_" + lab, mf))
    for nm, mf in a_list:
        a('    <motor name="act_%s" joint="%s" ctrlrange="%.1f %.1f" ctrllimited="true" gear="1"/>' % (nm, nm, -mf, mf))
    a('  </actuator>')
    a('</mujoco>')
    xml = "\n".join(lines)
    out_xml = os.path.join(HERE, "roxy_track_v3.xml")
    open(out_xml, "w", encoding="utf-8").write(xml)

    # meta
    meta = {"names": NAMES, "parents": PARENTS, "rest_local_quat_xyzw": {n: [float(x) for x in loc_q[n]] for n in NAMES},
            "rest_local_pos": {n: [float(x) for x in loc_p[n]] for n in NAMES},
            "rest_world_pos": {n: [float(x) for x in wpos[n]] for n in NAMES},
            "rest_world_quat_xyzw": {n: [float(x) for x in wq[n]] for n in NAMES},
            "armature_world_quat_xyzw": [float(x) for x in arm_w],
            "joints": [], "actuators": [nm for nm, _ in a_list],
            "axes": {}}
    for n in NAMES:
        if n in jd:
            meta["axes"][n] = {"X": [float(x) for x in jd[n][0][1]], "lo": [float(x[2]) for x in jd[n]], "hi": [float(x[3]) for x in jd[n]]}
            for (lab, ax, lo, hi) in jd[n]:
                meta["joints"].append({"name": n.replace(" ", "_") + "_" + lab, "bone": n, "axis": lab,
                                       "vec": [float(x) for x in ax], "lo": math.radians(lo), "hi": math.radians(hi)})
    json.dump(meta, open(os.path.join(HERE, "roxy_track_v3_meta.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("joints", len(meta["joints"]), "actuators", len(a_list), "body mass sum",
          round(sum(inertia(n)[0] for n in NAMES), 2))
    return xml


if __name__ == "__main__":
    build()
