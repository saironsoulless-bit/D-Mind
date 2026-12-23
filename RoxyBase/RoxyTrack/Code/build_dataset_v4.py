"""build_dataset_v3.py — полный ретаргет v3 (LAFAN1/CMU/Bandai/SOMA/100STYLE) → npz на 21 кость + root.

Раскладка (Data/dataset_v3):
  npz/<dataset>/<clip_idx>.npz  — names(21), local_quat (T,21,4) f32, root_pos (T,3) f32,
                                    world_quat (T,21,4) f32, world_pos (T,21,3) f32(=FK), fps f32, src_fps, scale, frames
  ledger.csv — clip_id,dataset,status,frames,out_frames,path,error
  dataset_manifest.csv — clip_id,dataset,frames,fps,out_frames,npz,split
  splits/{train,val,test}.txt — clip_id
  counts.json
Холд-ауты: по 5% клипов из каждого датасета (детерминированно по хэшу clip_id) → val, ещё 2% → test;
остальные train. Клипы с ошибкой в splits не попадают; статус в ledger.
Запуск: python build_dataset_v3.py [--jobs 10] [--limit N]
"""
import argparse, csv, hashlib, json, os, sys, traceback, time
from multiprocessing import Pool

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
sys.path.insert(0, HERE)
from bvh2roxy_v3 import retarget_bvh_v3  # noqa: E402

MAN = os.path.join(ROOT, "Data", "manifest.csv")
OUT = os.path.join(ROOT, "Data", "dataset_v4")
NPZ = os.path.join(OUT, "npz")

# dataset name in manifest -> MAP key in bvh2roxy_v2
DS_MAP = {"LAFAN1": "LAFAN1", "CMU_MoCap": "CMU_MoCap", "BandaiNamco": "BandaiNamco",
          "SomaUniform": "SOMA_uniform", "100STYLE": "100STYLE"}
KEEP = list(DS_MAP)


def _hash01(s):
    return int(hashlib.md5(s.encode("utf-8")).hexdigest()[:8], 16) / 0xFFFFFFFF


def _work(job):
    idx, clip_id, ds, src_path, n_frames = job
    out_dir = os.path.join(NPZ, ds)
    out_path = os.path.join(out_dir, "%06d.npz" % idx)
    t0 = time.time()
    try:
        r = retarget_bvh_v3(src_path, DS_MAP[ds], fps_out=30.0)
        a = r["local_quat"]; b = r["root_pos"]
        if a.ndim != 3 or a.shape[1] != 21 or a.shape[2] != 4 or a.shape[0] == 0 or a.shape[0] != r["frames"]:
            raise ValueError("bad local_quat shape %s" % (a.shape,))
        if not np.isfinite(a).all() or not np.isfinite(b).all() or not np.isfinite(r["world_quat"]).all():
            raise ValueError("non-finite values")
        os.makedirs(out_dir, exist_ok=True)
        np.savez_compressed(out_path, names=np.asarray(r["names"]), local_quat=a.astype(np.float32),
                            root_pos=b.astype(np.float32), world_quat=r["world_quat"].astype(np.float32),
                            world_pos=r["world_pos"].astype(np.float32),
                            fps=np.float32(30.0), src_fps=np.float32(r.get("src_fps") or 0.0),
                            scale=np.float32(r.get("scale") or 0.0), frames=np.int32(r["frames"]))
        return (idx, clip_id, ds, "ok", int(n_frames), int(r["frames"]), out_path, "", round(time.time() - t0, 3))
    except Exception as e:
        return (idx, clip_id, ds, "fail", int(n_frames), 0, out_path, (str(e) or traceback.format_exc())[:300], round(time.time() - t0, 3))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--jobs", type=int, default=10)
    ap.add_argument("--limit", type=int, default=0)
    ap.add_argument("--only", default="")
    args = ap.parse_args()
    os.makedirs(NPZ, exist_ok=True)
    rows = [r for r in csv.DictReader(open(MAN, encoding="utf-8-sig")) if r["dataset"] in DS_MAP]
    by_ds = {d: [r for r in rows if r["dataset"] == d] for d in KEEP}
    order = []
    for ds in KEEP:
        for r in by_ds[ds]:
            order.append(r)
    if args.only:
        order = [r for r in order if r["dataset"] in args.only.split(",")]
    if args.limit:
        order = order[:args.limit]
    # index for filenames = stable per dataset
    idx_map = {}
    for ds in KEEP:
        for i, r in enumerate(by_ds[ds]):
            idx_map[r["clip_id"]] = i
    jobs = [(idx_map[r["clip_id"]], r["clip_id"], r["dataset"], r["source_path"], r["n_frames"]) for r in order]
    print("jobs:", len(jobs), flush=True)
    t0 = time.time()
    ledger_path = os.path.join(OUT, "ledger.csv")
    done = set()
    if os.path.exists(ledger_path):
        for r in csv.DictReader(open(ledger_path, encoding="utf-8-sig")):
            if r.get("status") == "ok":
                done.add(r["clip_id"])
    jobs = [j for j in jobs if j[1] not in done]
    print("remaining:", len(jobs), flush=True)
    lf = open(ledger_path, "a", encoding="utf-8", newline="") if jobs else None
    if lf and os.path.getsize(ledger_path) == 0:
        lf.write("clip_id,dataset,status,src_frames,out_frames,path,error,seconds\n")
    n_ok = 0; n_fail = 0
    with Pool(args.jobs) as pool:
        for k, res in enumerate(pool.imap_unordered(_work, jobs, chunksize=1)):
            idx, clip_id, ds, status, sf, of, path, err, secs = res
            lf.write('"%s","%s","%s",%d,%d,"%s","%s",%s\n' % (clip_id, ds, status, sf, of, path.replace('"', ''), err.replace('"', "'"), secs))
            if k % 50 == 0:
                lf.flush()
                print("%d/%d ok=%d fail=%d %.1fs" % (k + 1, len(jobs), n_ok, n_fail, time.time() - t0), flush=True)
            if status == "ok": n_ok += 1
            else: n_fail += 1; print("FAIL", clip_id, err, flush=True)
    if lf: lf.close()
    print("DONE ok=%d fail=%d total %.1fs" % (n_ok, n_fail, time.time() - t0))
    # summary / splits
    if not args.limit and not args.only:
        summarize()


def summarize():
    rows = list(csv.DictReader(open(os.path.join(OUT, "ledger.csv"), encoding="utf-8-sig")))
    ok = [r for r in rows if r["status"] == "ok"]
    bad = [r for r in rows if r["status"] != "ok"]
    man = {r["clip_id"]: r for r in csv.DictReader(open(MAN, encoding="utf-8-sig"))}
    os.makedirs(os.path.join(OUT, "splits"), exist_ok=True)
    split = {"train": [], "val": [], "test": []}
    manrows = []
    for r in ok:
        cid = r["clip_id"]
        h = _hash01(cid)
        s = "val" if h < 0.05 else ("test" if h < 0.07 else "train")
        split[s].append(cid)
        manrows.append({"clip_id": cid, "dataset": r["dataset"], "frames": r["out_frames"], "fps": "30.0",
                        "out_frames": r["out_frames"], "npz": r["path"], "split": s,
                        "src_frames": r["src_frames"], "n_joints_src": man.get(cid, {}).get("n_joints", "")})
    for s, ids in split.items():
        open(os.path.join(OUT, "splits", s + ".txt"), "w", encoding="utf-8").write("\n".join(ids) + "\n")
    with open(os.path.join(OUT, "dataset_manifest.csv"), "w", encoding="utf-8", newline="") as f:
        w = csv.DictWriter(f, fieldnames=["clip_id", "dataset", "frames", "fps", "out_frames", "npz", "split", "src_frames", "n_joints_src"])
        w.writeheader()
        for r in manrows: w.writerow(r)
    cnt = {}
    for r in ok:
        c = cnt.setdefault(r["dataset"], {"clips": 0, "frames": 0})
        c["clips"] += 1; c["frames"] += int(r["out_frames"])
    out = {"datasets": cnt, "total_clips": len(ok), "total_frames": sum(c["frames"] for c in cnt.values()),
           "failed": len(bad), "failed_by_dataset": {},
           "splits": {s: len(v) for s, v in split.items()},
           "split_frames": {s: sum(int(next(x["out_frames"] for x in ok if x["clip_id"] == cid)) for cid in ids) for s, ids in split.items()},
           "frames_definition": "30 fps output frames, T-prefix trimmed, 21 bones",
           "bone_set": "Hips,Spine,Chest,Neck,Head,LeftShoulder..LeftHand,RightShoulder..RightHand,Left leg..LeftToe,Right leg..RightToe (21)",
           "file_fields": ["names", "local_quat(T,21,4)", "root_pos(T,3)", "world_quat", "world_pos", "fps", "src_fps", "scale", "frames"]}
    for r in bad:
        out["failed_by_dataset"][r["dataset"]] = out["failed_by_dataset"].get(r["dataset"], 0) + 1
    json.dump(out, open(os.path.join(OUT, "counts.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    open(os.path.join(OUT, "failed.txt"), "w", encoding="utf-8").write("\n".join(r["clip_id"] + " :: " + r["error"] for r in bad) + "\n")
    print(json.dumps(out, ensure_ascii=False)[:1500])


if __name__ == "__main__":
    main()

