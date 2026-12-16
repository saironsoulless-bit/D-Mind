import glob, os
from PIL import Image, ImageDraw

d = r"C:\SAIRON\Roxy\Docs\ck_frames"
files = sorted(glob.glob(os.path.join(d, "f*.png")))
if not files:
    print("кадров нет")
    raise SystemExit

print("кадров:", len(files))
frames = [Image.open(f).convert("RGB") for f in files]
W, H = frames[0].size
print("размер:", W, "x", H)

out_gif = r"C:\SAIRON\Roxy\Docs\walk_400k.gif"
gif = []
for i, im in enumerate(frames):
    cap = Image.new("RGB", (W, H + 40), (9, 10, 13))
    cap.paste(im, (0, 40))
    dr = ImageDraw.Draw(cap)
    t = i * 0.1
    dr.text((14, 10), f"checkpoint 400k   t={t:.1f}s   frame {i}",
            fill=(230, 230, 235))
    gif.append(cap)

gif[0].save(out_gif, save_all=True, append_images=gif[1:],
            duration=100, loop=0, optimize=True)
print("GIF:", out_gif, os.path.getsize(out_gif), "байт")

# контактный лист
cols, rows = 8, 5
tw, th = W // 4, H // 4
sheet = Image.new("RGB", (cols * tw + (cols + 1) * 6, rows * (th + 20) + 6), (12, 13, 17))
dr = ImageDraw.Draw(sheet)
for i, im in enumerate(frames[:cols * rows]):
    r, c = divmod(i, cols)
    x = 6 + c * (tw + 6)
    y = 6 + r * (th + 20)
    sheet.paste(im.resize((tw, th), Image.LANCZOS), (x, y))
    dr.text((x + 2, y + th + 3), f"{i*0.1:.1f}s", fill=(200, 205, 215))
out_sheet = r"C:\SAIRON\Roxy\Docs\walk_400k_sheet.png"
sheet.save(out_sheet)
print("SHEET:", out_sheet, os.path.getsize(out_sheet), "байт")
