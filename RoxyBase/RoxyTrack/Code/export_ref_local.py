"""export_ref_local.py — v2, шаг 1: нативные localRotation всех 163 костей из RefCapture (R_Walking, R_Dwarf_Idle, R_Fast_Run).

Формат .bin: int32 N, int32 nb, затем N строк:
   for b in 0..nb-1: 4 float32 (lx,ly,lz,lw) localRotation (как в нативном клипе)
   затем 3 float32: world position Hips
"""
import csv, os, struct
import numpy as np

REF = r"D:\Mind\SAIRON\RoxyBase\Docs\RefCapture"
OUT = r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\unity\Assets\StreamingAssets\v2"
CLIPS = ["R_Walking", "R_Dwarf_Idle", "R_Fast_Run"]


def main():
    os.makedirs(OUT, exist_ok=True)
    bones = list(csv.DictReader(open(os.path.join(REF, "bones.csv"), encoding="utf-8")))
    names = [r["name"] for r in bones]
    nb = len(names)
    open(os.path.join(OUT, "bones.txt"), "w", encoding="utf-8").write("\n".join(names))
    clips = {r["name"]: r for r in csv.DictReader(open(os.path.join(REF, "clips.csv"), encoding="utf-8"))}
    for cname in CLIPS:
        fn = clips[cname]["file"]
        rows = list(csv.DictReader(open(os.path.join(REF, fn), encoding="utf-8")))
        fr = {}
        for r in rows:
            fr.setdefault(int(r["frame"]), {})[r["bone"]] = r
        fs = sorted(fr)
        N = len(fs)
        arr = np.zeros((N, nb, 4), np.float32)
        root = np.zeros((N, 3), np.float32)
        for i, f in enumerate(fs):
            d = fr[f]
            for j, n in enumerate(names):
                r = d[n]
                arr[i, j] = [float(r["lx"]), float(r["ly"]), float(r["lz"]), float(r["lw"])]
            h = d["Hips"]
            root[i] = [float(h["px"]), float(h["py"]), float(h["pz"])]
        inter = np.concatenate([arr.reshape(N, nb * 4), root], axis=1).astype(np.float32)  # по-кадрово: local+root
        with open(os.path.join(OUT, cname + ".bin"), "wb") as fo:
            fo.write(struct.pack("<ii", N, nb))
            inter.tofile(fo)
        print(cname, "N", N, "nb", nb)
    print("bytes:", os.path.getsize(os.path.join(OUT, CLIPS[0] + ".bin")))


if __name__ == "__main__":
    main()
