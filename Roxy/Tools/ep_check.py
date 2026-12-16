import csv, collections

p = r"C:\Users\Анна\AppData\LocalLow\SAIRON\Roxy Simulation\logs\observations.csv"
rows = list(csv.DictReader(open(p, encoding="utf-8")))
eps = collections.defaultdict(list)
for r in rows:
    eps[r["episode"]].append(r)

bz = -99.0
best_ep = None
for ep, rs in eps.items():
    z = max(float(x["pelvisZ"]) for x in rs)
    if z > bz:
        bz, best_ep = z, ep

rs = sorted(eps[best_ep], key=lambda x: float(x["t"]))
print(f"лучший эпизод {best_ep}: Z до {bz:.2f}  (1-й столбик на 1.80)")
print()
print(" t      таз    Z     скорость")
step = max(1, len(rs) // 10)
for r in rs[::step]:
    print(f" {float(r['t']):5.2f} {float(r['pelvisY']):5.2f} "
          f"{float(r['pelvisZ']):5.2f} {float(r['forwardSpeed_mps']):7.2f}")

zs = sorted((max(float(x['pelvisZ']) for x in rr) for rr in eps.values()), reverse=True)
print()
print("топ-10 макс Z:", [round(x, 2) for x in zs[:10]])
print("медиана:", round(zs[len(zs)//2], 2))
