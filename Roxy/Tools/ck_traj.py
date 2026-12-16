import csv

p = r"C:\SAIRON\Roxy\Docs\checkpoint_RoxyAgent-399920.onnx.csv"
rows = list(csv.DictReader(open(p)))
print("строк:", len(rows))
if not rows:
    raise SystemExit

t = [float(r["t"]) for r in rows]
h = [float(r["pelvisY"]) for r in rows]
f = [float(r["forwardSpeed"]) for r in rows]
tr = [float(r["travel"]) for r in rows]

print(f"время: {max(t):.2f} с")
print(f"таз: {min(h):.2f} .. {max(h):.2f}")
print(f"скорость вперёд: {min(f):.2f} .. {max(f):.2f}")
print(f"travel: {max(tr):.3f} м")
print()
print("динамика (t, таз, скорость, travel):")
for r in rows[::max(1, len(rows)//12)]:
    print(f"  {r['t']:>6} {r['pelvisY']:>6} {r['forwardSpeed']:>8} {r['travel']:>7}")

up = sum(1 for x in f if x > 0.2)
print(f"\nзамеров со скоростью >0.2 м/с: {up} из {len(f)}")
