"""summarize_dataset_v3.py — fast summary for Data/dataset_v3 (no O(n^2)).

Reads ledger.csv, verifies npz existence/shape on a sample, writes:
  counts.json, failed.txt, dataset_manifest.csv, splits/{train,val,test}.txt
Splits: hash-based per clip: val 5%, test 2% (of remaining), train rest.
"""
import csv, hashlib, json, os, random, sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
OUT = os.path.join(ROOT, "Data", "dataset_v4")
LEDGER = os.path.join(OUT, "ledger.csv")


def h01(s):
    return int(hashlib.md5(s.encode("utf-8")).hexdigest()[:8], 16) / 0xFFFFFFFF


def main():
    rows = list(csv.DictReader(open(LEDGER, encoding="utf-8-sig")))
    ok = [r for r in rows if r["status"] == "ok"]
    bad = [r for r in rows if r["status"] != "ok"]
    print("ledger", len(rows), "ok", len(ok), "bad", len(bad))
    by = {}
    for r in ok:
        d = by.setdefault(r["dataset"], {"clips": 0, "frames": 0, "src_frames": 0})
        d["clips"] += 1; d["frames"] += int(r["out_frames"]); d["src_frames"] += int(r["src_frames"])
    split = {"train": [], "val": [], "test": []}
    man = []
    for r in ok:
        cid = r["clip_id"]; h = h01(cid)
        s = "val" if h < 0.05 else ("test" if h < 0.07 else "train")
        split[s].append((cid, int(r["out_frames"]), r["dataset"], r["path"]))
        man.append({"clip_id": cid, "dataset": r["dataset"], "out_frames": r["out_frames"], "fps": "30.0",
                    "npz": r["path"], "split": s, "src_frames": r["src_frames"]})
    os.makedirs(os.path.join(OUT, "splits"), exist_ok=True)
    for s, v in split.items():
        with open(os.path.join(OUT, "splits", s + ".txt"), "w", encoding="utf-8") as f:
            f.write("\n".join(x[0] for x in v) + "\n")
    with open(os.path.join(OUT, "dataset_manifest.csv"), "w", encoding="utf-8", newline="") as f:
        w = csv.DictWriter(f, fieldnames=["clip_id", "dataset", "out_frames", "fps", "npz", "split", "src_frames"])
        w.writeheader()
        for m in man: w.writerow(m)
    counts = {"datasets": by, "total_clips": len(ok), "total_frames": sum(d["frames"] for d in by.values()),
              "total_src_frames": sum(d["src_frames"] for d in by.values()),
              "failed": len(bad), "failed_by_dataset": {},
              "splits": {s: len(v) for s, v in split.items()},
              "split_frames": {s: sum(x[1] for x in v) for s, v in split.items()},
              "split_by_dataset": {s: {d: sum(1 for x in v if x[2] == d) for d in by} for s, v in split.items()},
              "frames_definition": "30 fps output frames after T-prefix trim",
              "fps": 30.0, "bones": 21, "src_datasets": sorted(by),
              "note": "100STYLE INCLUDED by user decision 2026-12-23"}
    for r in bad:
        counts["failed_by_dataset"][r["dataset"]] = counts["failed_by_dataset"].get(r["dataset"], 0) + 1
    json.dump(counts, open(os.path.join(OUT, "counts.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    open(os.path.join(OUT, "failed.txt"), "w", encoding="utf-8").write("\n".join(r["clip_id"] + " :: " + r["error"] for r in bad) + "\n")
    # verify a random sample of npz
    random.seed(7); sample = random.sample(ok, 5000)
    bads = 0; nf = 0
    for r in sample:
        try:
            d = np.load(r["path"]); a = d["local_quat"]; b = d["root_pos"]
            if a.shape[1:] != (21, 4) or len(a) != int(r["out_frames"]) or b.shape != (len(a), 3) or not np.isfinite(a).all() or not np.isfinite(b).all():
                bads += 1
            nf += 1
        except Exception as e:
            bads += 1
    counts["sample_checked"] = nf; counts["sample_bad"] = bads
    json.dump(counts, open(os.path.join(OUT, "counts.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print(json.dumps({k: counts[k] for k in ("total_clips", "total_frames", "splits", "split_frames", "sample_checked", "sample_bad")}, ensure_ascii=False))
    for d, v in by.items(): print("%-12s %6d clips %10d frames" % (d, v["clips"], v["frames"]))


if __name__ == "__main__":
    main()

