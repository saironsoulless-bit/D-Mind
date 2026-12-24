"""contact_filter.py — контакт-фильтр кандидатов на устойчивые walk-клипы (dataset_v4).

Критерии (приказ директора):
  margin CoM/опора > 0 в >=50% кадров
  ncon >= 2 в >=50% кадров
  скорость root < 0.8 м/с  (и в целевой полосе 0.3–0.8 м/с как walking)
  стоп-ошибка p95 <= 0.10 м (v4-метрики: FK residual стоп/пальцев, как в ik_gate_v3)
Разбивка по датасетам, распределение скоростей, риск переобучения если 1 источник.
"""
import argparse, csv, json, os, sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from track_env import RoxyTrackEnv, bad_clip_ids  # noqa: E402
from roxy_model import NAMES  # noqa: E402

ROOT = os.path.dirname(HERE)
V4 = os.path.join(ROOT, "Data", "dataset_v4")
CONTACT = [NAMES.index(n) for n in ("Left Foot", "Right Foot", "Left Toe", "Right Toe")]


def frame_stats(env, Q, A, wp, frames):
    m = env.m
    bids = [m.body(n.replace(" ", "_")).id for n in NAMES]
    fr = sorted(set(int(f) for f in frames if 0 <= int(f) < len(Q)))
    ms = []; ns = []; pe = []
    for f in fr:
        env._ensure_ref(); dr = env._dref
        dr.qpos[:] = Q[f]; dr.qvel[:] = 0.0
        env.mj.mj_forward(m, dr)
        ys = env._sole_heights(dr)
        dr.qpos[1] -= float(ys.min()); env.mj.mj_forward(m, dr)
        ys = env._sole_heights(dr)
        # margin CoM vs опора (как track_env.ref_margin, но по dr)
        pts = [(dr.geom_xpos[g][0], dr.geom_xpos[g][2]) for i, g in enumerate(env._sole) if ys[i] < 0.01]
        if pts:
            pts = np.asarray(pts); com = dr.subtree_com[1]
            dx = min(com[0] - pts[:, 0].min(), pts[:, 0].max() - com[0])
            dz = min(com[2] - pts[:, 1].min(), pts[:, 1].max() - com[2])
            ms.append(float(min(dx, dz)))
        ns.append(int((ys < 0.005).sum()))
        # стоп-ошибка: FK residual по Foot/Toe (модель vs npz world_pos)
        pe.append(np.linalg.norm(dr.xpos[bids] - wp[f], axis=1)[CONTACT])
    pe = np.concatenate(pe) if pe else np.zeros(1)
    return floats(ms), ns, float(np.percentile(pe, 95))


def floats(x):
    return [float(v) for v in x]


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", default=os.path.join(ROOT, "Data", "bc", "stable_candidates_v2.json"))
    ap.add_argument("--per-clip-frames", type=int, default=30)
    ap.add_argument("--max-clips", type=int, default=0)
    args = ap.parse_args()
    bad = bad_clip_ids()
    man = list(csv.DictReader(open(os.path.join(V4, "dataset_manifest.csv"), encoding="utf-8")))
    env = RoxyTrackEnv()
    rng = np.random.default_rng(0)

    def info(row):
        d = np.load(row["npz"], allow_pickle=True)
        Q, A = env.r.qpos_seq(d)
        wp = np.asarray(d["world_pos"], float)
        rp = np.asarray(d["root_pos"], float)
        T = len(Q)
        if T < 60:
            return None
        sp = np.linalg.norm(np.diff(rp[:, [0, 2]], axis=0), axis=1) * 30.0
        fr = np.linspace(0, T - 1, args.per_clip_frames).astype(int)
        ms, ns, pe = frame_stats(env, Q, A, wp, fr)
        ms = np.array(ms) if ms else np.array([-1.0]); ns = np.array(ns)
        return {"frac_margin_pos": float((ms > 0).mean()), "frac_ncon2": float((ns >= 2).mean()),
                "ncon_mean": float(ns.mean()), "margin_mean": float(ms.mean()),
                "speed_mean": float(sp.mean()), "speed_p50": float(np.median(sp)),
                "foot_p95": float(pe), "T": int(T),
                "speed_in_band": bool(0.3 <= float(sp.mean()) <= 0.8)}

    # 1) быстрый префильтр по скорости: все walk-like + CMU (по скорости), без 100STYLE
    pool = []
    for r in man:
        if r["dataset"] == "100STYLE" or r["clip_id"] in bad:
            continue
        if "walk" in r["clip_id"].lower():
            pool.append(r)
    # CMU: нет слова walk в id -> берём все CMU, отфильтруем по скорости
    cmu = [r for r in man if r["dataset"] == "CMU_MoCap" and r["clip_id"] not in bad]
    print("walk-like pool", len(pool), "CMU pool", len(cmu))
    # префильтр скорости (быстро, без env)
    def speed_of(r):
        d = np.load(r["npz"], allow_pickle=True)
        rp = np.asarray(d["root_pos"], float)
        if len(rp) < 2: return -1.0
        return float(np.linalg.norm(np.diff(rp[:, [0, 2]], axis=0), axis=1).mean() * 30.0)

    cands = []
    for r in pool + cmu:
        try:
            s = speed_of(r)
        except Exception:
            continue
        if 0.3 <= s <= 0.8:
            cands.append((r, s))
    print("speed-prefiltered (0.3-0.8 m/s):", len(cands))
    # ограничить по датасетам
    by_ds = {}
    for r, s in cands:
        by_ds.setdefault(r["dataset"], []).append((r, s))
    print("by dataset:", {k: len(v) for k, v in by_ds.items()})
    # 2) детальные метрики (sample)
    details = []
    for ds, lst in by_ds.items():
        rng.shuffle(lst)
        lim = len(lst) if args.max_clips == 0 else min(len(lst), max(20, args.max_clips // max(1, len(by_ds))))
        for r, s in lst[:lim]:
            try:
                env._cache.clear(); env.set_clip(r["npz"])
                q = info(r)
            except Exception:
                q = None
            if q is None:
                continue
            q.update({"dataset": ds, "clip_id": r["clip_id"], "npz": r["npz"]})
            q["pass"] = bool(q["frac_margin_pos"] >= 0.5 and q["frac_ncon2"] >= 0.5 and q["speed_mean"] < 0.8
                              and q["foot_p95"] <= 0.10 and q["speed_in_band"])
            details.append(q)
    passed = [d for d in details if d["pass"]]
    passed.sort(key=lambda d: (d["dataset"], -d["frac_margin_pos"]))
    # 3) выборка 10-30 (по датасетам максимум 30, минимум 10; если меньше — честно)
    sel = passed[:60]
    # отчет
    speed = np.array([d["speed_mean"] for d in sel]) if sel else np.array([0])
    rep = {"criteria": {"frac_margin_pos_min": 0.5, "frac_ncon2_min": 0.5, "speed_max": 0.8,
                        "speed_band": [0.3, 0.8], "foot_p95_max": 0.10},
           "pool": {"walk_like": len(pool), "cmu": len(cmu), "speed_prefiltered": len(cands)},
           "evaluated": len(details), "passed": len(passed), "selected": len(sel),
           "by_dataset": {ds: {"evaluated": sum(1 for d in details if d["dataset"] == ds),
                               "passed": sum(1 for d in passed if d["dataset"] == ds),
                               "selected": sum(1 for d in sel if d["dataset"] == ds)} for ds in by_ds},
           "speed_dist": {"mean": float(speed.mean()), "p10": float(np.percentile(speed, 10)),
                          "p50": float(np.percentile(speed, 50)), "p90": float(np.percentile(speed, 90)),
                          "min": float(speed.min()), "max": float(speed.max())},
           "selected_clips": [{"dataset": d["dataset"], "clip_id": d["clip_id"], "npz": d["npz"],
                               "frac_margin_pos": round(d["frac_margin_pos"], 3), "frac_ncon2": round(d["frac_ncon2"], 3),
                               "speed_mean": round(d["speed_mean"], 3), "foot_p95": round(d["foot_p95"], 4),
                               "T": d["T"]} for d in sel]}
    json.dump(rep, open(args.out, "w"), indent=1)
    print("EVALUATED %d PASSED %d SELECTED %d" % (len(details), len(passed), len(sel)))
    print("by_dataset:", json.dumps(rep["by_dataset"]))
    print("speed_dist:", json.dumps(rep["speed_dist"]))
    for d in sel[:30]:
        print("  %-12s %-55s margin>0 %.2f ncon2 %.2f v %.2f ft %.3f" % (
            d["dataset"], d["clip_id"][-55:], d["frac_margin_pos"], d["frac_ncon2"], d["speed_mean"], d["foot_p95"]))
    print("saved", args.out)


if __name__ == "__main__":
    main()
