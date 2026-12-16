import csv, collections, os

p = r"C:\Users\Анна\AppData\LocalLow\SAIRON\Roxy Simulation\logs\observations.csv"
rows = list(csv.DictReader(open(p, encoding="utf-8")))
eps = collections.defaultdict(list)
for r in rows:
    eps[r["episode"]].append(r)

print("эпизодов в CSV:", len(eps))
z_all = [float(r["pelvisZ"]) for r in rows]
print(f"Z по всем: {min(z_all):.2f} .. {max(z_all):.2f}   (1-й столбик на 1.80)")

deep = []
for ep, rs in eps.items():
    zmax = max(float(x["pelvisZ"]) for x in rs)
    if zmax > 1.5:
        deep.append((ep, zmax, rs))

print(f"эпизодов, дошедших до Z>1.5: {len(deep)}")
deep.sort(key=lambda t: -t[1])
for ep, zmax, rs in deep[:3]:
    rs = sorted(rs, key=lambda x: float(x["t"]))
    h = [float(x["pelvisY"]) for x in rs]
    t = max(float(x["t"]) for x in rs)
    print(f"  эпизод {ep}: Z до {zmax:.2f}, таз {min(h):.2f}..{max(h):.2f}, {t:.1f} с")

# распределение финальных Z
finals = []
for ep, rs in eps.items():
    rs = sorted(rs, key=lambda x: float(x["t"]))
    finals.append(float(rs[-1]["pelvisZ"]))
pos = sum(1 for f in finals if f > 0.2)
neg = sum(1 for f in finals if f < -0.2)
print(f"\nфинальные позиции: впереди {pos}, позади {neg}, всего {len(finals)}")
