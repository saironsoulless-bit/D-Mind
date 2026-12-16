import glob, os
from PIL import Image

shots = r"C:\SAIRON\Roxy\Stage17_Motion\shots"
files = sorted(glob.glob(os.path.join(shots, "clone_*.png")))
im = Image.open(files[10]).convert("RGB")
W, H = im.size

# доля НЕ-белых и не-фоновых пикселей в центральной области
crop = im.crop((int(W*0.25), int(H*0.15), int(W*0.75), int(H*0.95)))
px = list(crop.getdata())
n = len(px)
white = sum(1 for r,g,b in px if r>235 and g>235 and b>235)
black = sum(1 for r,g,b in px if r<25 and g<25 and b<28)
colored = n - white - black
print(f"размер кадра {W}x{H}")
print(f"пикселей в области: {n}")
print(f"белых:   {100*white/n:5.1f}%   (высокий процент = клон БЕЛЫЙ)")
print(f"чёрных:  {100*black/n:5.1f}%")
print(f"цветных: {100*colored/n:5.1f}%  (это текстура)")

# средний цвет «цветных» пикселей — если он серый, текстуры нет
cols = [(r,g,b) for r,g,b in px if not(r>235 and g>235 and b>235) and not(r<25 and g<25 and b<28)]
if cols:
    ar = sum(c[0] for c in cols)//len(cols)
    ag = sum(c[1] for c in cols)//len(cols)
    ab = sum(c[2] for c in cols)//len(cols)
    sat = max(ar,ag,ab) - min(ar,ag,ab)
    print(f"средний цвет модели: RGB({ar},{ag},{ab})  насыщенность={sat}")
    print("ВЕРДИКТ:", "ТЕКСТУРА ЕСТЬ" if (sat > 12 or abs(ar-ag) > 10) else "ПОХОЖЕ НА СЕРУЮ ЗАЛИВКУ")
