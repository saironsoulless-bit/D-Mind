import os, glob, re
from PIL import Image, ImageDraw

shots = r"C:\SAIRON\Roxy\Stage17_Motion\shots"
log = r"C:\SAIRON\Roxy\Docs\clone_transition.log"
out_gif = r"C:\SAIRON\Roxy\Docs\clone_transition.gif"
out_sheet = r"C:\SAIRON\Roxy\Docs\clone_transition_sheet.png"

files = sorted(glob.glob(os.path.join(shots, "clone_*.png")))
if not files:
    print("NO FRAMES")
    raise SystemExit(1)

frames = [Image.open(f).convert("RGB") for f in files]
W, H = frames[0].size

# --- подписи из лога ---
labels = {}
if os.path.exists(log):
    for line in open(log, encoding="utf-8", errors="ignore"):
        m = re.match(r"кадр (\d+)\s+t=([\d,\.]+)с\s+фаза=([\d,\.]+)\s+вес=([\d,\.]+)", line.strip())
        if m:
            idx = int(m.group(1)); labels[idx] = (m.group(2), m.group(3), m.group(4))

# --- GIF (видео-эквивалент) ---
# 30 кадров по ~14 fps = ~2.1 c реального времени; для наглядности 10 fps
gif_frames = []
for i, im in enumerate(frames):
    t, ph, w = labels.get(i, ("?", "?", "?"))
    cap = Image.new("RGB", (W, H + 46), (9, 10, 13))
    cap.paste(im, (0, 46))
    d = ImageDraw.Draw(cap)
    d.text((14, 8), f"frame {i:02d}   t={t}s   phase={ph}   blend={w}", fill=(230, 230, 235))
    gif_frames.append(cap)

gif_frames[0].save(out_gif, save_all=True, append_images=gif_frames[1:],
                   duration=100, loop=0, optimize=True)
print("GIF:", out_gif, os.path.getsize(out_gif), "bytes")

# --- контактный лист 6x5 с подписями ---
cols, rows = 6, 5
tw, th = W // 3, H // 3
sheet = Image.new("RGB", (cols * tw + (cols + 1) * 8, rows * (th + 26) + 8), (12, 13, 17))
d = ImageDraw.Draw(sheet)
for i, im in enumerate(frames):
    r, c = divmod(i, cols)
    x = 8 + c * (tw + 8)
    y = 8 + r * (th + 26)
    sheet.paste(im.resize((tw, th), Image.LANCZOS), (x, y))
    t, ph, w = labels.get(i, ("?", "?", "?"))
    d.text((x + 2, y + th + 5), f"{i:02d} t={t}", fill=(200, 205, 215))
sheet.save(out_sheet)
print("SHEET:", out_sheet, os.path.getsize(out_sheet), "bytes")
print("frames:", len(frames), "size:", W, "x", H)
