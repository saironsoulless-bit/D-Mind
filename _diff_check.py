import os, glob
from PIL import Image, ImageChops

shots = r"C:\SAIRON\Roxy\Stage17_Motion\shots"
files = sorted(glob.glob(os.path.join(shots, "clone_*.png")))
frames = [Image.open(f).convert("L") for f in files]

print("кадр  изменилось_пикс  bbox_изменений")
prev = None
for i, f in enumerate(frames):
    if prev is None:
        prev = f
        print(f"{i:>4}  {'-':>14}")
        continue
    d = ImageChops.difference(prev, f)
    bbox = d.getbbox()
    # считаем пиксели, где разница заметна
    hist = d.histogram()
    changed = sum(hist[12:])          # всё, что ярче 12 уровней
    bw = (bbox[2]-bbox[0]) if bbox else 0
    bh = (bbox[3]-bbox[1]) if bbox else 0
    print(f"{i:>4}  {changed:>14}  {bbox if bbox else '-'}  ({bw}x{bh})")
    prev = f
