import csv, collections

p = r"C:\Users\Анна\AppData\LocalLow\SAIRON\Roxy Simulation\logs\observations.csv"
rows = list(csv.DictReader(open(p, encoding="utf-8")))
eps = collections.defaultdict(list)
for r in rows:
    eps[r["episode"]].append(r)

best_ep = None
best_z = -99
for ep, rs in eps.items():
    z = max(float(x["pelvisZ"]) for x in rs)
    if z > best_z:
        best_z, best_ep = z, ep

rs = sorted(eps[best_ep], key=lambda x: float(x["t"]))
print(f"лучший эпизод {best_ep}: Z до {best_z:.2f} (2-й столбик на 3.60)")
print()
print(" t     таз    Z      скорость")
step = max(1, len(rs) // 14)
for r in rs[::step]:
    print(f" {float(r['t']):5.2f} {float(r['pelvisY']):5.2f} "
          f"{float(r['pelvisZ']):6.2f} {float(r['forwardSpeed_mps']):8.2f}")

# распределение максимального Z по эпизодам
mx = sorted((max(float(x["pelvisZ"]) for x in rs) for rs in eps.values()), reverse=True)
print()
print("топ-10 максимальных Z:", [round(x, 2) for x in mx[:10]])
print("медиана максимального Z:", round(mx[len(mx)//2], 2))
