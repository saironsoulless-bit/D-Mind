import re, sys

log = r"C:\Users\Анна\AppData\LocalLow\SAIRON\Roxy Simulation\Player.log"
t = open(log, encoding="utf-8", errors="ignore").read()

# Пары (таз, метры) из строки [SC] t=...
rows = re.findall(r"таз=([\d,\.]+) gain=[\d\.]+ метров=([-\d,\.]+)", t)
if not rows:
    print("НЕТ ДАННЫХ")
    raise SystemExit

h = [float(a.replace(",", ".")) for a, b in rows]
m = [float(b.replace(",", ".")) for a, b in rows]

n = len(h)
stand = 100.0 * sum(1 for x in h if x > 0.80) / n
upright_m = [mm for hh, mm in zip(h, m) if hh > 0.80]

print("замеров %d | стоя %.0f%%" % (n, stand))
print("метры всего: макс %.2f" % max(m))
if upright_m:
    print("метры ПРИ ТАЗ>0.80: макс %.2f" % max(upright_m))
else:
    print("метры ПРИ ТАЗ>0.80: НЕТ (все метры набраны лёжа)")

# сколько времени подряд стоит вертикально
best = cur = 0
for x in h:
    cur = cur + 1 if x > 0.80 else 0
    best = max(best, cur)
print("длиннейшая серия стоя: %d замеров (~%.1f с)" % (best, best * 0.5))
