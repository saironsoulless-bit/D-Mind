"""bvh2roxy_v2.py — конвертер BVH -> Roxy (v2, по конвенции эталона).

Идея: переносим МИРОВЫЕ ориентации костей источника через rest-выравнивание M_j
(M_j: rest-направление кости source -> rest-направление кости Roxy; один раз на кость):
    world_target_j(t) = M_j * q_src_world_j(t) * M_j^T * rest_world_target_j
    local_target_j(t) = inv(world_target_parent(t)) * world_target_j(t)
Hips: M_hips по фрейму таза source (left-right ось, up) -> rest-фрейм таза Roxy.
Локальные дельты берутся от rest (identity в BVH), qy-хаков нет, q_from_two-направления нет.
Зеркало X: pos x*=-1, q=(x,y,z,w)->(x,-y,-z,w). Sign alignment до и после ресемплинга.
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
# какую кость источника брать для направления/оси
MAP = {"LAFAN1": {"Hips": "Hips", "Spine": "Spine", "Chest": "Spine2", "Neck": "Neck", "Head": "Head",
                  "Left Shoulder": "LeftShoulder", "Left Arm": "LeftArm", "Left Elbow": "LeftForeArm", "Left Hand": "LeftHand",
                  "Right Shoulder": "RightShoulder", "Right Arm": "RightArm", "Right Elbow": "RightForeArm", "Right Hand": "RightHand",
                  "Left leg": "LeftUpLeg", "Left Knee": "LeftLeg", "Left Foot": "LeftFoot", "Left Toe": "LeftToe",
                  "Right leg": "RightUpLeg", "Right Knee": "RightLeg", "Right Foot": "RightFoot", "Right Toe": "RightToe"},
       "BandaiNamco": {"Hips": "Hips", "Spine": "Spine", "Chest": "Chest", "Neck": "Neck", "Head": "Head",
                  "Left Shoulder": "Shoulder_L", "Left Arm": "UpperArm_L", "Left Elbow": "LowerArm_L", "Left Hand": "Hand_L",
                  "Right Shoulder": "Shoulder_R", "Right Arm": "UpperArm_R", "Right Elbow": "LowerArm_R", "Right Hand": "Hand_R",
                  "Left leg": "UpperLeg_L", "Left Knee": "LowerLeg_L", "Left Foot": "Foot_L", "Left Toe": "Toes_L",
                  "Right leg": "UpperLeg_R", "Right Knee": "LowerLeg_R", "Right Foot": "Foot_R", "Right Toe": "Toes_R"},
       "100STYLE": {"Hips": "Hips", "Spine": "Chest", "Chest": "Chest4", "Neck": "Neck", "Head": "Head",
                  "Left Shoulder": "LeftCollar", "Left Arm": "LeftShoulder", "Left Elbow": "LeftElbow", "Left Hand": "LeftWrist",
                  "Right Shoulder": "RightCollar", "Right Arm": "RightShoulder", "Right Elbow": "RightElbow", "Right Hand": "RightWrist",
                  "Left leg": "LeftHip", "Left Knee": "LeftKnee", "Left Foot": "LeftAnkle", "Left Toe": "LeftToe",
                  "Right leg": "RightHip", "Right Knee": "RightKnee", "Right Foot": "RightAnkle", "Right Toe": "RightToe"},
       "CMU_MoCap": {"Hips": "Hips", "Spine": "LowerBack", "Chest": "Spine1", "Neck": "Neck", "Head": "Head",
                  "Left Shoulder": "LeftShoulder", "Left Arm": "LeftArm", "Left Elbow": "LeftForeArm", "Left Hand": "LeftHand",
                  "Right Shoulder": "RightShoulder", "Right Arm": "RightArm", "Right Elbow": "RightForeArm", "Right Hand": "RightHand",
                  "Left leg": "LeftUpLeg", "Left Knee": "LeftLeg", "Left Foot": "LeftFoot", "Left Toe": "LeftToeBase",
                  "Right leg": "RightUpLeg", "Right Knee": "RightLeg", "Right Foot": "RightFoot", "Right Toe": "RightToeBase"},
       "SOMA_uniform": {"Hips": "Hips", "Spine": "Spine1", "Chest": "Chest", "Neck": "Neck1", "Head": "Head",
                  "Left Shoulder": "LeftShoulder", "Left Arm": "LeftArm", "Left Elbow": "LeftForeArm", "Left Hand": "LeftHand",
                  "Right Shoulder": "RightShoulder", "Right Arm": "RightArm", "Right Elbow": "RightForeArm", "Right Hand": "RightHand",
                  "Left leg": "LeftLeg", "Left Knee": "LeftShin", "Left Foot": "LeftFoot", "Left Toe": "LeftToeBase",
                  "Right leg": "RightLeg", "Right Knee": "RightShin", "Right Foot": "RightFoot", "Right Toe": "RightToeBase"}}


# ---------------- quaternion helpers (xyzw) ----------------
def qmul(a, b):
    ax, ay, az, aw = a[..., 0], a[..., 1], a[..., 2], a[..., 3]
    bx, by, bz, bw = b[..., 0], b[..., 1], b[..., 2], b[..., 3]
    return np.stack([aw*bx+ax*bw+ay*bz-az*by, aw*by-ax*bz+ay*bw+az*bx, aw*bz+ax*by-ay*bx+az*bw, aw*bw-ax*bx-ay*by-az*bz], -1)


def qconj(q):
    return np.stack([-q[..., 0], -q[..., 1], -q[..., 2], q[..., 3]], -1)


def qrot(q, v):
    x, y, z, w = q[..., 0], q[..., 1], q[..., 2], q[..., 3]
    vx, vy, vz = v[..., 0], v[..., 1], v[..., 2]
    ix = w*vx + y*vz - z*vy; iy = w*vy + z*vx - x*vz; iz = w*vz + x*vy - y*vx; iw = -x*vx - y*vy - z*vz
    return np.stack([ix*w + iw*-x + iy*-z - iz*-y, iy*w + iw*-y + iz*-x - ix*-z, iz*w + iw*-z + ix*-y - iy*-x], -1)


def qnorm(q):
    return q / np.maximum(np.linalg.norm(q, axis=-1, keepdims=True), 1e-12)


def axisq(angles, ax):
    s = np.sin(angles*0.5); c = np.cos(angles*0.5)
    q = np.zeros(angles.shape + (4,)); q[..., ax] = s; q[..., 3] = c
    return q


# ---------------- BVH ----------------
def parse_bvh(path, max_frames=None):
    with open(path, "r", errors="replace") as f:
        lines = f.read().splitlines()
    joints = []; parents = []; offsets = []; channels = []
    stack = []; pending = None; cur = -1; in_end = False; end_depth = 0; motion_idx = None
    for i, raw in enumerate(lines):
        s = raw.strip()
        if s == "MOTION": motion_idx = i + 1; break
        if in_end:
            if s == "{": end_depth += 1
            elif s == "}":
                end_depth -= 1
                if end_depth == 0: in_end = False
            continue
        if s.startswith("ROOT ") or s.startswith("JOINT "):
            cur = len(joints); joints.append(s.split(None, 1)[1]); parents.append(stack[-1] if stack else -1)
            channels.append([]); offsets.append([0.0, 0.0, 0.0]); pending = cur
        elif s == "End Site": cur = -1; pending = None; in_end = True; end_depth = 0
        elif s == "{":
            if pending is not None: stack.append(pending); pending = None
        elif s == "}":
            if stack: stack.pop()
            cur = -1
        elif s.startswith("OFFSET") and cur >= 0:
            v = s.split()[1:4]; offsets[cur] = [float(v[0]), float(v[1]), float(v[2])]
        elif s.startswith("CHANNELS") and cur >= 0:
            parts = s.split(); channels[cur] = parts[2:2+int(parts[1])]
    n = len(lines); i = motion_idx; frames = None; ftime = None
    while i is not None and i < n:
        s = lines[i].strip()
        if s.startswith("Frames:"): frames = int(s.split(":")[1])
        elif s.startswith("Frame Time:"): ftime = float(s.split(":")[1])
        elif s: break
        i += 1
    data = np.loadtxt(lines[i:], dtype=np.float64) if (i is not None and i < n) else np.zeros((0, 0))
    if data.ndim == 1: data = data[None, :]
    if frames is not None and data.shape[0] > frames: data = data[:frames]
    if max_frames: data = data[:max_frames]
    return {"joints": joints, "parents": np.array(parents, np.int32), "offsets": np.array(offsets, np.float64),
            "channels": channels, "motion": data, "fps": (1.0/ftime) if ftime and ftime > 0 else None, "n_frames": data.shape[0]}


def fk(m):
    J = len(m["joints"]); parents = m["parents"]; T = m["n_frames"]
    cstart = np.cumsum([0] + [len(c) for c in m["channels"]])
    lrot = np.zeros((T, J, 4)); lrot[..., 3] = 1.0
    lpos = np.zeros((T, J, 3)); haspos = np.zeros(J, bool)
    AX = {"X": 0, "Y": 1, "Z": 2}
    for j in range(J):
        ch = m["channels"][j]; st = cstart[j]; q = np.zeros((T, 4)); q[:, 3] = 1.0
        for k, c in enumerate(ch):
            ax = AX.get(c[0].upper())
            if ax is None: continue
            cl = c.lower()
            if "rotation" in cl: q = qmul(q, axisq(m["motion"][:, st+k] * (np.pi/180.0), ax))
            elif "position" in cl: lpos[:, j, ax] += m["motion"][:, st+k]; haspos[j] = True
        lrot[:, j] = q
    pos = np.zeros((T, J, 3)); rot = np.zeros((T, J, 4)); rot[..., 3] = 1.0
    for j in range(J):
        p = parents[j]; off = m["offsets"][j]
        trans = lpos[:, j] if haspos[j] else np.broadcast_to(off, (T, 3))
        if p < 0: pos[:, j] = trans; rot[:, j] = lrot[:, j]
        else:
            pos[:, j] = pos[:, p] + qrot(rot[:, p], trans)
            rot[:, j] = qmul(rot[:, p], lrot[:, j])
    return pos, rot, lrot


def frame_from(v, up):
    v = v / np.linalg.norm(v); u = up - v * np.dot(up, v)
    if np.linalg.norm(u) < 1e-6:
        u = np.array([1.0, 0, 0]) - v * v[0]
    u = u / np.linalg.norm(u); w = np.cross(v, u)
    return np.stack([v, u, w], axis=1)   # columns


def rot_from_frames(Ft, Fs):
    return Ft @ Fs.T


def matrix_to_quat(R):
    t = np.trace(R)
    if t > 0:
        s = math.sqrt(t + 1.0) * 2; w = 0.25*s
        x = (R[2, 1] - R[1, 2]) / s; y = (R[0, 2] - R[2, 0]) / s; z = (R[1, 0] - R[0, 1]) / s
    elif R[0, 0] > R[1, 1] and R[0, 0] > R[2, 2]:
        s = math.sqrt(1.0 + R[0, 0] - R[1, 1] - R[2, 2]) * 2
        w = (R[2, 1] - R[1, 2]) / s; x = 0.25*s; y = (R[0, 1] + R[1, 0]) / s; z = (R[0, 2] + R[2, 0]) / s
    elif R[1, 1] > R[2, 2]:
        s = math.sqrt(1.0 + R[1, 1] - R[0, 0] - R[2, 2]) * 2
        w = (R[0, 2] - R[2, 0]) / s; x = (R[0, 1] + R[1, 0]) / s; y = 0.25*s; z = (R[1, 2] + R[2, 1]) / s
    else:
        s = math.sqrt(1.0 + R[2, 2] - R[0, 0] - R[1, 1]) * 2
        w = (R[1, 0] - R[0, 1]) / s; x = (R[0, 2] + R[2, 0]) / s; y = (R[1, 2] + R[2, 1]) / s; z = 0.25*s
    q = np.array([x, y, z, w]); return q / np.linalg.norm(q)


def load_roxy():
    sk = json.load(open(SKEL, encoding="utf-8"))
    wq = {n: np.array(sk[n]["worldQuat"], float) for n in NAMES}
    wpos = {n: np.array(sk[n]["worldPos"], float) for n in NAMES}
    arm = np.array(sk["Armature"]["worldQuat"], float)
    # rest local
    rest_local = {}
    for b in NAMES:
        p = PARENTS[b]
        pw = wq[p] if p is not None else arm
        rest_local[b] = qnorm(qmul(qconj(pw), wq[b]))
    return wq, wpos, rest_local, arm


def retarget_bvh_v2(bvh_path, dataset, max_frames=None, fps_out=30.0, verbose=False):
    m = parse_bvh(bvh_path, max_frames=max_frames)
    pos, rot, lrot = fk(m)
    # mirror X
    pos = pos.copy(); pos[..., 0] *= -1
    rot = rot.copy(); rot[..., 1] *= -1; rot[..., 2] *= -1
    idx = {n: i for i, n in enumerate(m["joints"])}
    mp = MAP[dataset]
    T = m["n_frames"]; FPS = m["fps"]
    wq_t, wpos_t, rest_local_t, arm_w = load_roxy()
    # source rest pose = кадр 0 (T-поза в LAFAN1); нулевая локальная поза BVH — НЕ T-поза
    REST_FRAME = 0
    rest_s = pos[REST_FRAME].copy()
    rot_rest = rot[REST_FRAME].copy()
    # M_j per bone
    R = {}
    for b in NAMES:
        if b == "Hips":
            # pelvis frame: left-right (Left leg - Right leg), up (Spine - Hips)
            lr_s = rest_s[idx[mp["Left leg"]]] - rest_s[idx[mp["Right leg"]]]
            up_s = rest_s[idx[mp["Spine"]]] - rest_s[idx[mp["Hips"]]]
            lr_t = wpos_t["Left leg"] - wpos_t["Right leg"]; up_t = wpos_t["Spine"] - wpos_t["Hips"]
            Fs = frame_from(lr_s, up_s); Ft = frame_from(lr_t, up_t)
            R[b] = rot_from_frames(Ft, Fs)
            if verbose: print("M_hips det", np.linalg.det(R[b]))
            continue
        p = PARENTS[b]; tip = None
        for cand in NAMES:
            if PARENTS.get(cand) == b: tip = cand; break
        if tip is None:  # leaf: use source joint axes: no direction -> identity
            R[b] = np.eye(3)
            continue
        v_s = rest_s[idx[mp[tip]]] - rest_s[idx[mp[b]]]
        v_t = wpos_t[tip] - wpos_t[b]
        Fs = frame_from(v_s, np.array([0.0, 1.0, 0.0])); Ft = frame_from(v_t, np.array([0.0, 1.0, 0.0]))
        R[b] = rot_from_frames(Ft, Fs)
    # world target
    wq_target = {}
    for b in NAMES:
        Rm = R[b]; Rm_q = matrix_to_quat(Rm)
        # delta from source rest: D = q_src_world(t) * inv(q_src_world(rest))
        D = qmul(rot[:, idx[mp[b]]], np.broadcast_to(qconj(rot_rest[idx[mp[b]]]), (T, 4)))
        qt = qmul(qmul(Rm_q, D), qconj(Rm_q))
        wq_target[b] = qmul(qt, wq_t[b])
    # local
    local = np.zeros((T, 21, 4))
    for j, b in enumerate(NAMES):
        p = PARENTS[b]
        if p is None:
            local[:, j] = qmul(qconj(np.broadcast_to(arm_w, (T, 4))), wq_target[b])
        else:
            local[:, j] = qmul(qconj(wq_target[p]), wq_target[b])
    # sign alignment before resample
    for j in range(21):
        for t in range(1, T):
            if np.dot(local[t, j], local[t-1, j]) < 0: local[t, j] = -local[t, j]
    # root position
    s_h = pos[:, idx[mp["Hips"]]]
    feet = [idx[mp[f]] for f in ["Left Foot", "Right Foot", "Left Toe", "Right Toe"] if mp[f] in idx]
    feet_y = np.min(np.stack([pos[:, i][:, 1] for i in feet], axis=1), axis=1)
    src_hip_rel = s_h[:, 1] - feet_y
    roxy_hip_h = wpos_t["Hips"][1] - min(wpos_t["Left Foot"][1], wpos_t["Left Toe"][1])
    scale = roxy_hip_h / max(1e-6, float(np.median(src_hip_rel)))
    root = np.zeros((T, 3))
    root[:, 0] = (s_h[:, 0] - s_h[0, 0]) * scale + wpos_t["Hips"][0]
    root[:, 2] = (s_h[:, 2] - s_h[0, 2]) * scale + wpos_t["Hips"][2]
    root[:, 1] = (s_h[:, 1] - feet_y) * scale + min(wpos_t["Left Foot"][1], wpos_t["Left Toe"][1])
    # resample
    if fps_out and FPS and abs(FPS - fps_out) > 1e-3:
        new_t = np.arange(0, T / FPS, 1.0 / fps_out); i2 = np.clip(np.round(new_t * FPS).astype(int), 0, T - 1)
        local = local[i2]; root = root[i2]; T = len(i2)
        for j in range(21):
            for t in range(1, T):
                if np.dot(local[t, j], local[t-1, j]) < 0: local[t, j] = -local[t, j]
    # world from local for output (consistent world_quat = parent*local)
    wq_out = np.zeros((T, 21, 4))
    for j, b in enumerate(NAMES):
        p = PARENTS[b]
        wq_out[:, j] = qmul(np.broadcast_to(arm_w, (T, 4)), local[:, j]) if p is None else qmul(wq_out[:, NAMES.index(p)], local[:, j])
    # world positions via FK from local (using rest offsets from skeleton)
    wpos_out = np.zeros((T, 21, 3)); wpos_out[:, 0] = root
    for j, b in enumerate(NAMES):
        p = PARENTS[b]
        if p is None: continue
        pi = NAMES.index(p)
        # convert: world_pos[b] = world_pos[p] + world_quat[p]*conj(rest_world[p]) * (rest_world_pos[b]-rest_world_pos[p])
        delta = qmul(wq_out[:, pi], np.broadcast_to(qconj(wq_t[p]), (T, 4)))
        vec = wpos_t[b] - wpos_t[p]
        wpos_out[:, j] = wpos_out[:, pi] + qrot(delta, np.broadcast_to(vec, (T, 3)))
    return {"names": NAMES, "local_quat": local.astype(np.float32), "root_pos": root.astype(np.float32),
            "world_quat": wq_out.astype(np.float32), "world_pos": wpos_out.astype(np.float32),
            "fps": float(fps_out or FPS), "frames": T, "scale": float(scale), "src_fps": float(FPS) if FPS else 0.0}


if __name__ == "__main__":
    p = sys.argv[1] if len(sys.argv) > 1 else r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\raw\lafan1\lafan1\walk1_subject1.bvh"
    ds = sys.argv[2] if len(sys.argv) > 2 else "LAFAN1"
    r = retarget_bvh_v2(p, ds, max_frames=900, fps_out=30.0)
    n = r["names"]; wq = r["world_quat"].astype(float); T = r["frames"]
    def tw(b):
        q = qmul(wq[:, n.index(b)], np.broadcast_to(qconj(wq[0:1, n.index(b)]), (T, 4)))
        return np.degrees(np.unwrap(2 * np.arctan2(q[:, 1], q[:, 3])))
    for b in ["Hips", "Spine", "Left leg", "Left Foot", "Left Hand"]:
        y = tw(b); print(b, "delta-yaw span", round(float(y.max() - y.min()), 1))
    print("T", T)
