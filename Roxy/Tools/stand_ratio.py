import re, sys

log = r"C:\Users\Анна\AppData\LocalLow\SAIRON\Roxy Simulation\Player.log"
t = open(log, encoding="utf-8", errors="ignore").read()

h = [float(x.replace(",", ".")) for x in re.findall(r"таз=([\d,\.]+) ", t)]
m = [float(x.replace(",", ".")) for x in re.findall(r"метров=([-\d,\.]+)", t)]

if not h:
    print("НЕТ ДАННЫХ")
    raise SystemExit

n = len(h)
stand = 100.0 * sum(1 for x in h if x > 0.80) / n
fallen = 100.0 * sum(1 for x in h if x < 0.60) / n
print("замеров %d | стоя %d%% | лежа %d%% | метров макс %.2f" %
      (n, stand, fallen, max(m) if m else 0))
