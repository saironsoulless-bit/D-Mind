"""ik_gate_v3.py — IK-гейт dataset_v4: воспроизводимость референса моделью (FK residual).

Метрика (на клип): по кадрам qpos <- A_ref, FK модели -> xpos/xquat 21 тела,
сравниваем с эталонными world_pos/world_quat (в системе модели), считаем:
  pos_err  — евклидова ошибка позиции тела (м)
  rot_err  — угол между ориентациями (град)
Агрегаты: p50 / p95 / max по всем кадрам и телам, отдельно по группам:
  contacts (Foot/Toe) vs body (остальные).
Дополнительно: continuity (max |Δугол| между кадрами, рад), mirror (L/R асимметрия по статике),
yaw drift (изменение курса root за клип).

Критерий: p95(pos) < 0.05 м -> PASS. Если bad сосредоточен в contacts -> фильтр клипов;
если рассыпан по телу -> whole-body IK как блокер ходьбы.
"""
import argparse, csv, json, os, sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from roxy_model import Roxy, NAMES  # noqa: E402
from track_env import bad_clip_ids  # noqa: E402

ROOT = os.path.dirname(HERE)
V4 = os.path.join(ROOT, "Data", "dataset_v4")
CONTACT_BONES = {"Left Foot", "Right Foot", "Left Toe", "Right Toe"}
BODY_BONES = [n for n in NAMES if n not in CONTACT_BONES]


def quat_deg(a, b):
    d = np.abs(np.sum(np.asarray(a) * np.asarray(b), axis=-1))
    return np.degrees(2 * np.arccos(np.clip(d, -1, 1)))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--clips", type=int, default=100)
    ap.add_argument("--frames", type=int, default=40)
    ap.add_argument("--seed", type=int, default=0)
    ap.add_argument("--out", default=os.path.join(ROOT, "Data", "bc", "ik_gate_v3.json"))
    args = ap.parse_args()
    rng = np.random.default_rng(args.seed)
    bad = bad_clip_ids()
    rows = [r for r in csv.DictReader(open(os.path.join(V4, "dataset_manifest.csv"), encoding="utf-8"))
            if r["dataset"] != "100STYLE" and r["clip_id"] not in bad]
    # равномерно по датасетам
    by_ds = {}
    for r in rows:
        by_ds.setdefault(r["dataset"], []).append(r)
    per = max(1, args.clips // max(1, len(by_ds)))
    sel = []
    for ds, lst in by_ds.items():
        k = min(per, len(lst))
        sel += [lst[i] for i in rng.choice(len(lst), k, replace=False)]
    env_r = Roxy()
    res = []
    for r in sel:
        try:
            d = np.load(r["npz"], allow_pickle=True)
            wp = np.asarray(d["world_pos"], float)
            wq_raw = np.asarray(d["world_quat"], float)
            wq = wq_raw[:, :, [3, 0, 1, 2]]   # npz world_quat (T,21,4) = xyzw -> wxyz
            Q, A = env_r.qpos_seq(d)
            T = len(Q)
            if T < 5:
                continue
            fr = rng.integers(0, T - 1, size=min(args.frames, T))
            pe = []; re = []
            pe_c = []; re_c = []; pe_b = []; re_b = []
            for f in fr:
                env_r.d.qpos[:] = Q[int(f)]
                env_r.mj.mj_forward(env_r.m, env_r.d)
                # модель в своей системе; эталон — в world_pos (та же система, но без grounding сдвига)
                diff = env_r.d.xpos[[env_r.m.body(n.replace(" ", "_")).id for n in NAMES]] - wp[int(f)]
                dist = np.linalg.norm(diff, axis=1)
                qm = env_r.d.xquat[[env_r.m.body(n.replace(" ", "_")).id for n in NAMES]]
                ang = quat_deg(qm, wq[int(f)])
                pe.append(dist); re.append(ang)
                for i, n in enumerate(NAMES):
                    if n in CONTACT_BONES:
                        pe_c.append(dist[i]); re_c.append(ang[i])
                    else:
                        pe_b.append(dist[i]); re_b.append(ang[i])
            pe = np.concatenate(pe); re = np.concatenate(re)
            dtheta = np.abs(np.diff(A, axis=0))
            res.append({"dataset": r["dataset"], "clip_id": r["clip_id"],
                        "pos_p50": float(np.percentile(pe, 50)), "pos_p95": float(np.percentile(pe, 95)),
                        "pos_max": float(pe.max()),
                        "rot_p50": float(np.percentile(re, 50)), "rot_p95": float(np.percentile(re, 95)),
                        "contacts_pos_p95": float(np.percentile(pe_c, 95)) if pe_c else None,
                        "body_pos_p95": float(np.percentile(pe_b, 95)) if pe_b else None,
                        "max_dtheta": float(dtheta.max()) if len(dtheta) else 0.0})
        except Exception as e:
            res.append({"clip_id": r["clip_id"], "error": str(e)[:80]})
    ok = [x for x in res if "pos_p95" in x]
    if not ok:
        print("нет успешных клипов"); return
    p95 = np.array([x["pos_p95"] for x in ok]); p50 = np.array([x["pos_p50"] for x in ok])
    r95 = np.array([x["rot_p95"] for x in ok])
    c95 = np.array([x["contacts_pos_p95"] for x in ok if x["contacts_pos_p95"] is not None])
    b95 = np.array([x["body_pos_p95"] for x in ok if x["body_pos_p95"] is not None])
    thr = 0.05
    print("IK-гейт v3: %d клипов (%d ошибок)" % (len(ok), len(res) - len(ok)))
    print("  pos_err p50 по клипам: %.4f м | p95: %.4f | max: %.4f" % (p50.mean(), p95.mean(), p95.max()))
    print("  rot_err p95: %.2f град" % r95.mean())
    print("  contacts p95: %.4f | body p95: %.4f" % (c95.mean(), b95.mean()))
    print("  PASS (p95<%.2f): %d/%d = %.0f%%" % (thr, (p95 < thr).sum(), len(p95), 100 * (p95 < thr).mean()))
    bad_clips = [x for x in ok if x["pos_p95"] >= thr]
    if bad_clips:
        cnt_c = sum(1 for x in bad_clips if (x["contacts_pos_p95"] or 0) > (x["body_pos_p95"] or 0))
        print("  bad клипов %d: контакты доминируют в %d, тело в %d" % (len(bad_clips), cnt_c, len(bad_clips) - cnt_c))
        for x in bad_clips[:8]:
            print("    %-50s p95 %.3f (contacts %.3f, body %.3f)" % (x["clip_id"][:50], x["pos_p95"],
                                                                     x["contacts_pos_p95"] or -1, x["body_pos_p95"] or -1))
    json.dump({"summary": {"n": len(ok), "pos_p50": float(p50.mean()), "pos_p95": float(p95.mean()),
                           "pos_p95_max": float(p95.max()), "rot_p95": float(r95.mean()),
                           "contacts_p95": float(c95.mean()), "body_p95": float(b95.mean()),
                           "pass_rate": float((p95 < thr).mean()), "threshold": thr},
               "clips": res}, open(args.out, "w"), indent=1)
    print("  saved", args.out)


if __name__ == "__main__":
    main()
