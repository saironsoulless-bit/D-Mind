"""export_player_data.py — экспорт эпизодов для HTML-плеера.

Пишет player/player_data.json:
  * bones: имя -> {parent, rest worldPos} для 163 костей Roxy (иерархия для проволочной модели)
  * episodes: [{clip, ckpt, frames: [{t, policy: {q(wxyz,163), root}, ref: {...}, metrics}], summary}]
Ограничение: expортируем 40 костей (тело + конечности), чтобы файл был небольшим;
пальцы — по флагу --fingers (30 фаланг).
"""
import argparse, csv, json, os, sys
import numpy as np
import torch

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from track_env import RoxyTrackEnv  # noqa: E402
from roxy_model import NAMES  # noqa: E402
from ppo_track2 import Policy, torso_up_y  # noqa: E402

ROOT = os.path.dirname(HERE)
BC = os.path.join(ROOT, "Data", "bc")
OUTDIR = os.path.join(ROOT, "Player")
V2 = os.path.join(HERE, "unity", "Assets", "StreamingAssets", "v2")

BODY_BONES = ["Hips", "Spine", "Chest", "Neck", "Head",
              "Left Shoulder", "Left Arm", "Left Elbow", "Left Hand",
              "Right Shoulder", "Right Arm", "Right Elbow", "Right Hand",
              "Left leg", "Left Knee", "Left Foot", "Left Toe",
              "Right leg", "Right Knee", "Right Foot", "Right Toe"]
FINGER_BONES = ["Left Thumb 1", "Left Thumb 2", "Left Thumb 3",
                "Left Index 1", "Left Index 2", "Left Index 3",
                "Left Middle 1", "Left Middle 2", "Left Middle 3",
                "Left Ring 1", "Left Ring 2", "Left Ring 3",
                "Left Pinky 1", "Left Pinky 2", "Left Pinky 3",
                "Right Thumb 1", "Right Thumb 2", "Right Thumb 3",
                "Right Index 1", "Right Index 2", "Right Index 3",
                "Right Middle 1", "Right Middle 2", "Right Middle 3",
                "Right Ring 1", "Right Ring 2", "Right Ring 3",
                "Right Pinky 1", "Right Pinky 2", "Right Pinky 3"]


def _local_rot(q, v):
    return qrot(qconj(np.asarray(q, float)), np.asarray(v, float))


def qconj(q):
    return np.array([-q[0], -q[1], -q[2], q[3]])


def qmul(a, b):
    ax, ay, az, aw = a
    bx, by, bz, bw = b
    return np.array([aw * bx + ax * bw + ay * bz - az * by,
                     aw * by - ax * bz + ay * bw + az * bx,
                     aw * bz + ax * by - ay * bx + az * bw,
                     aw * bw - ax * bx - ay * by - az * bz])


def qrot(q, v):
    x, y, z, w = q
    vx, vy, vz = v
    ix = w * vx + y * vz - z * vy
    iy = w * vy + z * vx - x * vz
    iz = w * vz + x * vy - y * vx
    iw = -x * vx - y * vy - z * vz
    return np.array([ix * w + iw * -x + iy * -z - iz * -y,
                     iy * w + iw * -y + iz * -x - ix * -z,
                     iz * w + iw * -z + ix * -y - iy * -x])


def build_bones(skel, names):
    """Экспортирует parent + LOCAL смещение (в системе родителя), обрезая иерархию к Hips."""
    bones = {}
    for n in names:
        if n not in skel:
            continue
        _q = skel[n].get("worldQuat")
        if _q is not None:
            _q = [float(_q[3]), float(_q[0]), float(_q[1]), float(_q[2])]   # xyzw (Unity) -> wxyz
        bones[n] = {"parent": skel[n].get("parent"), "rest": skel[n].get("worldPos"), "wq": _q}
    out = {}
    hips_rest = np.array(bones["Hips"]["rest"], float)
    for n in names:
        if n not in bones:
            continue
        b = bones[n]; p = b["parent"]
        if n == "Hips":
            parent = None; local = [0.0, 0.0, 0.0]
        elif p not in bones or p == "Armature":
            parent = "Hips"; local = (np.array(b["rest"], float) - hips_rest).tolist()
        else:
            pq = qconj(np.array(bones[p].get("wq", [0, 0, 0, 1]), float))
            local = qrot(pq, np.array(b["rest"], float) - np.array(bones[p]["rest"], float)).tolist()
            parent = p
        out[n] = {"parent": parent, "local": [round(float(v), 6) for v in local]}
    return out


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--ckpts", nargs="+", default=[os.path.join(BC, "ppo_adapt.pt")])
    ap.add_argument("--clip", default="LAFAN1/walk1_subject1")
    ap.add_argument("--frames", type=int, default=120)
    ap.add_argument("--out", default=os.path.join(OUTDIR, "player_data.json"))
    ap.add_argument("--start", type=int, default=0)
    ap.add_argument("--gate_thr", type=float, default=0.0)   # >0 = velocity gate: g*BC + (1-g)*q_rest_work, g=clip(|ref_v_xz|/thr)
    args = ap.parse_args()
    skel = json.load(open(os.path.join(ROOT, "Data", "roxy_skeleton.json"), encoding="utf-8"))
    names = BODY_BONES + FINGER_BONES
    bones = build_bones(skel, names)
    # ТОЧНОСТЬ: локальные смещения тел 21 берём из rest-позы МОДЕЛИ (qpos0 FK), а не из json
    _e = RoxyTrackEnv()
    _e.mj.mj_resetData(_e.m, _e.d); _e.mj.mj_forward(_e.m, _e.d)
    _b = {n: _e.m.body(n.replace(" ", "_")).id for n in NAMES}
    _rp = {n: _e.d.xpos[_b[n]].copy() for n in NAMES}
    _rq = {n: _e.d.xquat[_b[n]].copy() for n in NAMES}
    for n in BODY_BONES:
        par = bones[n]["parent"]
        if par in _rp and n != "Hips":
            d = _rp[n] - _rp[par]
            bones[n] = {"parent": par, "local": [float(v) for v in _local_rot(_rq[par], d)]}
        elif n == "Hips":
            bones[n] = {"parent": None, "local": [0.0, 0.0, 0.0]}
    print("bones exported:", len(bones), "Hips local", bones["Hips"]["local"])
    man = os.path.join(ROOT, "Data", "dataset_v4", "dataset_manifest.csv")
    if args.clip.lower().endswith(".npz") and os.path.exists(args.clip):
        row = {"npz": args.clip, "clip_id": os.path.basename(args.clip)}
    else:
        row = [x for x in csv.DictReader(open(man, encoding="utf-8")) if x["clip_id"].startswith(args.clip)][0]
    env = RoxyTrackEnv()
    r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    env._cache.clear(); env.set_clip(row["npz"])
    episodes = []
    qw = np.load(os.path.join(BC, "q_rest_work.npy")).astype(np.float32)
    for cp in args.ckpts:
        ck = torch.load(cp, weights_only=False)
        pol = Policy(ck["obs_dim"], ck["act_dim"], ck["hidden"])
        pol.load_state_dict({k: v for k, v in ck["state_dict"].items() if k != "log_std"})
        pol.eval()
        env.reset(frame=int(args.start))
        frames = []
        surv = 0
        for k in range(args.frames):
            _ob = env.obs()
            with torch.no_grad():
                a = pol(torch.as_tensor(_ob[None], dtype=torch.float32)).numpy()[0]
            if args.gate_thr > 0:
                _v = _ob[209:212]; _sp = float(np.linalg.norm(_v[[0, 2]]))
                _g = float(np.clip(_sp / args.gate_thr, 0.0, 1.0))
                a = _g * a + (1.0 - _g) * qw
            env.step(np.clip(a, env.lo, env.hi))
            surv += 1
            t = min(env.frame, env.T - 1)
            ppos, pquat, _, _ = env.model_state()
            rpos, rquat, _, _ = env.ref_state(t)
            mp = float(np.linalg.norm(ppos - rpos, axis=1).mean())
            pol_q = np.zeros((len(names), 4), dtype=np.float32); pol_q[:, 0] = 1
            ref_q = np.zeros((len(names), 4), dtype=np.float32); ref_q[:, 0] = 1
            for i, n in enumerate(names):
                if n in NAMES:
                    j = NAMES.index(n)
                    pol_q[i] = pquat[j]; ref_q[i] = rquat[j]
                elif n in skel:
                    pol_q[i] = skel[n]["worldQuat"]; ref_q[i] = skel[n]["worldQuat"]
            frames.append({"t": round((k + 1) / 30.0, 3),
                           "policy": {"q": np.round(pol_q, 4).tolist(), "root": np.round(env.d.qpos[0:3], 4).tolist(),
                                      "p": np.round(np.asarray(ppos), 4).tolist()},
                           "ref": {"q": np.round(ref_q, 4).tolist(), "root": np.round(np.asarray(rpos[0]), 4).tolist(),
                                   "p": np.round(np.asarray(rpos), 4).tolist()},
                           "m": {"mpjpe": round(mp, 3), "ncon": env.policy_ncon(), "ncon_ref": env.ref_ncon(t),
                                 "h": round(float(env.d.qpos[1]), 3)}})
            # ТОТ ЖЕ ET, что в eval_ramp: состояние ПОСЛЕ шага, ref на новом кадре
            if float(env.d.qpos[1]) < 0.6 or torso_up_y(pquat) < 0.8 or mp > 0.8:
                break
        episodes.append({"ckpt": os.path.basename(cp), "clip": args.clip,
                         "frames": frames, "summary": {"survival_s": round(surv / 30.0, 2),
                                                       "mpjpe": round(float(np.mean([f["m"]["mpjpe"] for f in frames])), 3),
                                                       "flight": round(float(np.mean([1.0 if f["m"]["ncon"] == 0 and f["m"]["ncon_ref"] > 0 else 0.0 for f in frames])), 3)}})
        print("episode", os.path.basename(cp), "frames", len(frames), episodes[-1]["summary"])
    data = {"bones": bones, "order": names, "episodes": episodes,
            "meta": {"built": "export_player_data.py", "note": "q = world quats (wxyz), root = world pos"}}
    json.dump(data, open(args.out, "w"), separators=(",", ":"))
    print("saved", args.out, round(os.path.getsize(args.out) / 1e6, 2), "MB")


if __name__ == "__main__":
    main()
