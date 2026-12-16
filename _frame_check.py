import sys, os, glob
from PIL import Image
import statistics

d = r"C:\SAIRON\Roxy\Stage17_Motion\shots"
files = sorted(glob.glob(os.path.join(d, "clone_*.png")))
if not files:
    print("NO FRAMES"); sys.exit(1)

print(f"кадров: {len(files)}")

# фон задан в сборщике: (0.09, 0.10, 0.13)
BG = (23, 26, 33)

def analyze(path):
    im = Image.open(path).convert("RGB")
    W, H = im.size
    px = im.load()
    # грубая сетка 2x2 для скорости
    xs, ys, n = [], [], 0
    for y in range(0, H, 3):
        for x in range(0, W, 3):
            r, g, b = px[x, y]
            if abs(r-BG[0]) + abs(g-BG[1]) + abs(b-BG[2]) > 30:
                xs.append(x); ys.append(y); n += 1
    if n == 0:
        return dict(w=W, h=H, n=0, x0=0, x1=0, y0=0, y1=0, cx=0, cy=0)
    return dict(w=W, h=H, n=n*9,
                x0=min(xs), x1=max(xs), y0=min(ys), y1=max(ys),
                cx=sum(xs)/len(xs), cy=sum(ys)/len(ys))

prev = None
print(f"{'кадр':>4} {'пикс':>8} {'шир':>5} {'выс':>5} {'cx':>6} {'cy':>6} {'dy':>7} {'Δпикс%':>7}")
rows = []
for i, f in enumerate(files):
    a = analyze(f)
    hw = a['x1']-a['x0'] if a['n'] else 0
    hh = a['y1']-a['y0'] if a['n'] else 0
    dy = ""
    dp = ""
    if prev is not None and prev['n'] and a['n']:
        dy = f"{a['cx']-prev['cx']:+.1f}"
        dp = f"{100.0*(a['n']-prev['n'])/prev['n']:+.1f}"
    print(f"{i:>4} {a['n']:>8} {hw:>5} {hh:>5} {a['cx']:>6.1f} {a['cy']:>6.1f} {dy:>7} {dp:>7}")
    rows.append(a)
    prev = a

areas = [r['n'] for r in rows]
print()
print(f"площадь: мин={min(areas)} макс={max(areas)} медиана={statistics.median(areas)}")
w0 = rows[0]['x1']-rows[0]['x0']; h0 = rows[0]['y1']-rows[0]['y0']
wmax = max(r['x1']-r['x0'] for r in rows)
hmax = max(r['y1']-r['y0'] for r in rows)
print(f"габарит кадра 0: {w0}x{h0}   макс за серию: {wmax}x{hmax}   рост: {wmax/max(w0,1):.2f}x / {hmax/max(h0,1):.2f}x")
