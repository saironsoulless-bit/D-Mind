import csv, collections, os

p = r"C:\Users\Анна\AppData\LocalLow\SAIRON\Roxy Simulation\logs\observations.csv"
if not os.path.exists(p):
    print("CSV нет")
    raise SystemExit

rows = list(csv.DictReader(open(p, encoding="utf-8")))
if not rows:
    print("CSV пуст")
    raise SystemExit

eps = collections.defaultdict(list)
for r in rows:
    eps[r["episode"]].append(r)


def dur(rs):
    return max(float(x["t"]) for x in rs)


print(f"эпизодов: {len(eps)}")

# распределение времени жизни
durs = sorted(dur(rs) for rs in eps.values())
print(f"время жизни: медиана {durs[len(durs)//2]:.2f} с, "
      f"макс {durs[-1]:.2f} с, 90-й перцентиль {durs[int(len(durs)*0.9)]:.2f} с")

# лучший эпизод по ОЦЕНКЕ ПУТИ
best = None
for ep, rs in eps.items():
    rs = sorted(rs, key=lambda x: float(x["t"]))
    sp = [float(x["forwardSpeed_mps"]) for x in rs]
    t = dur(rs)
    # интегрируем скорость по времени
    dist = 0.0
    for i in range(1, len(rs)):
        dt = float(rs[i]["t"]) - float(rs[i-1]["t"])
        if dt > 0:
            dist += abs(sp[i]) * dt
    if best is None or dist > best[1]:
        best = (ep, dist, t, rs)

ep, dist, t, rs = best
print()
print(f"ЛУЧШИЙ эпизод #{ep}: оценка пути {dist:.2f} м за {t:.2f} с")
print(f"  нужно до 1-го столбика: 1.8 м")
print(f"  вердикт: {'ДОШЛА БЫ' if dist >= 1.8 else 'не дошла'}")
print()
print("  t     таз   скорость  ЦМ")
for r in rs[::max(1, len(rs)//12)]:
    print(f"  {float(r['t']):5.2f} {float(r['pelvisY']):5.3f} "
          f"{float(r['forwardSpeed_mps']):9.3f} {float(r['comErr_m']):6.3f}")

# сколько эпизодов прошли 1.8 м
passed = 0
for ep2, rs2 in eps.items():
    rs2 = sorted(rs2, key=lambda x: float(x["t"]))
    sp = [float(x["forwardSpeed_mps"]) for x in rs2]
    d = 0.0
    for i in range(1, len(rs2)):
        dt = float(rs2[i]["t"]) - float(rs2[i-1]["t"])
        if dt > 0:
            d += abs(sp[i]) * dt
    if d >= 1.8:
        passed += 1
print()
print(f"эпизодов с путём >= 1.8 м: {passed} из {len(eps)}")
