import csv, collections

p = r"C:\Users\Анна\AppData\LocalLow\SAIRON\Roxy Simulation\logs\observations.csv"
rows = list(csv.DictReader(open(p, encoding="utf-8")))
if not rows:
    print("CSV пуст")
    raise SystemExit

eps = collections.defaultdict(list)
for r in rows:
    eps[r["episode"]].append(r)

def dur(rs):
    return max(float(x["t"]) for x in rs)

best_ep, best_rs = max(eps.items(), key=lambda kv: dur(kv[1]))
best_rs = sorted(best_rs, key=lambda x: float(x["t"]))

print(f"эпизодов в CSV: {len(eps)}")
print(f"лучший эпизод #{best_ep}, длительность {dur(best_rs):.2f} с")
print()
print(" t     таз    скорость_вперёд   ЦМ")
for r in best_rs[::5][:14]:
    print(f" {float(r['t']):5.2f} {float(r['pelvisY']):6.3f} "
          f"{float(r['forwardSpeed_mps']):10.3f} {float(r['comErr_m']):7.3f}")

sp = [float(r["forwardSpeed_mps"]) for r in best_rs]
avg = sum(sp) / len(sp)
t_end = dur(best_rs)
print()
print(f"средняя скорость: {avg:.3f} м/с")
print(f"время жизни:      {t_end:.2f} с")
print(f"пройдено оценка:  {avg * t_end:.2f} м (нужно 1.8 м до 1-го столбика)")
print(f"макс скорость:    {max(sp):.3f} м/с")

# сколько эпизодов продвинулись достаточно
good = 0
for ep, rs in eps.items():
    s = [float(x["forwardSpeed_mps"]) for x in rs]
    d = dur(rs)
    if sum(s) / len(s) * d >= 1.8:
        good += 1
print(f"\nэпизодов, где оценка пути >= 1.8 м: {good} из {len(eps)}")
