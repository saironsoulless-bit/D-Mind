"""classify_candidates.py — переклассификация 21 кандидата:
  inplace (шаги на месте): ref_disp < 0.2 м за клип
  displacement (смещение): ref_disp >= 0.2 м
+ разбивка по скоростям, по датасетам. Фундамент curriculum ступени 2.
"""
import json, os
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
DATA = os.path.join(ROOT, "Data")
CAND = os.path.join(DATA, "bc", "stable_candidates_v2.json")
OUT = os.path.join(DATA, "bc", "candidates_v3_classified.json")


def main():
    cands = json.load(open(CAND, encoding="utf-8"))["selected_clips"]
    rows = []
    for c in cands:
        d = np.load(c["npz"], allow_pickle=True)
        rp = np.asarray(d["root_pos"], float)[:, [0, 2]]
        T = len(rp)
        disp = float(np.linalg.norm(rp[-1] - rp[0]))
        # оконная статистика (45 кадров = 1.5 с, как эпизод eval): случайные окна по клипу
        win = []
        if T > 46:
            for f0 in range(0, T - 45, 3):
                win.append(float(np.linalg.norm(rp[f0 + 45] - rp[f0])))
        win = np.array(win) if len(win) else np.array([disp])
        frac_win_disp = float((win >= 0.2).mean())
        frac_win_inpl = float((win < 0.2).mean())
        step = np.linalg.norm(np.diff(rp, axis=0), axis=1) * 30.0
        speed = float(step.mean())
        # скорость в середине клипа (устойчивее к разгону)
        mid = step[len(step) // 4: 3 * len(step) // 4]
        rows.append({"dataset": c["dataset"], "clip_id": c["clip_id"], "npz": c["npz"], "T": int(T),
                     "ref_disp": round(disp, 3), "speed_mean": round(speed, 3),
                     "speed_mid": round(float(mid.mean()), 3),
                     "speed_p10": round(float(np.percentile(step, 10)), 3),
                     "speed_p90": round(float(np.percentile(step, 90)), 3),
                     "median_win45_disp": round(float(np.median(win)), 3),
                     "frac_win45_disp_ge_02": round(frac_win_disp, 2),
                     "frac_win45_disp_lt_02": round(frac_win_inpl, 2),
                     "class_full": "inplace" if disp < 0.2 else "displacement",
                     "class_win": ("displacement" if frac_win_disp >= 0.5 else "inplace"),
                     "frac_margin_pos": c["frac_margin_pos"], "frac_ncon2": c["frac_ncon2"], "foot_p95": c["foot_p95"]})
    rows.sort(key=lambda r: (r["class_win"], r["ref_disp"]))
    cls = {"inplace_win": [r for r in rows if r["class_win"] == "inplace"],
           "displacement_win": [r for r in rows if r["class_win"] == "displacement"]}
    def speedstats(sub):
        if not sub: return None
        s = np.array([x["speed_mean"] for x in sub])
        return {"n": len(sub), "mean": round(float(s.mean()), 3), "p10": round(float(np.percentile(s, 10)), 3),
                "p50": round(float(np.median(s)), 3), "p90": round(float(np.percentile(s, 90)), 3),
                "min": round(float(s.min()), 3), "max": round(float(s.max()), 3)}
    rep = {"criteria": {"inplace": "ref_disp < 0.2 m", "displacement": "ref_disp >= 0.2 m",
                        "ref_disp": "||root_pos[-1]-root_pos[0]|| (x,z) по клипу, npz root_pos"},
           "n_total": len(rows),
           "counts": {k: len(v) for k, v in cls.items()},
           "counts_full_clip": {"inplace": sum(1 for r in rows if r["class_full"] == "inplace"),
                                "displacement": sum(1 for r in rows if r["class_full"] == "displacement")},
           "by_class": {k: {"speed_stats": speedstats(v),
                            "datasets": {ds: sum(1 for x in v if x["dataset"] == ds) for ds in sorted({x["dataset"] for x in v})}}
                        for k, v in cls.items()},
           "speed_bands": {"<0.3": sum(1 for x in rows if x["speed_mean"] < 0.3),
                           "0.3-0.5": sum(1 for x in rows if 0.3 <= x["speed_mean"] < 0.5),
                           "0.5-0.8": sum(1 for x in rows if 0.5 <= x["speed_mean"] < 0.8),
                           ">=0.8": sum(1 for x in rows if x["speed_mean"] >= 0.8)},
           "clips": rows}
    json.dump(rep, open(OUT, "w", encoding="utf-8"), indent=1)
    print("ALL", len(rows), rep["counts"])
    for k, v in cls.items():
        print("== %s (%d) speed %s" % (k, len(v), speedstats(v)))
        for x in v:
            print("   %-11s %-52s full %6.2f  medWin %5.2f  fracWin>=.2 %.2f  v %5.2f T %4d" % (
                x["dataset"], x["clip_id"][-52:], x["ref_disp"], x["median_win45_disp"],
                x["frac_win45_disp_ge_02"], x["speed_mean"], x["T"]))
    print("speed bands:", rep["speed_bands"])
    print("saved", OUT)


if __name__ == "__main__":
    main()
