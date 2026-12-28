"""gif_frames_peek.py — вытащить несколько кадров GIF (3-4), чтобы визуально проверить шаги."""
import sys, os
from PIL import Image
import numpy as np

src = sys.argv[1]
out = sys.argv[2]
im = Image.open(src)
n = getattr(im, 'n_frames', 1)
print('gif frames', n, 'size', im.size)
idx = [int(n * f) for f in (0.25, 0.5, 0.75, 0.95)]
tiles = []
for i in idx:
    im.seek(i); tiles.append(im.convert('RGB').copy())
w, h = tiles[0].size
sheet = Image.new('RGB', (w * 2, h * 2), (0, 0, 0))
for j, t in enumerate(tiles):
    sheet.paste(t, ((j % 2) * w, (j // 2) * h))
sheet = sheet.resize((w, h))
sheet.save(out)
print('saved', out, idx)
