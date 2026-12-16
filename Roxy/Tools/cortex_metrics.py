import re, sys

path = sys.argv[1] if len(sys.argv) > 1 else r"C:\SAIRON\results\roxy_cortex2\run_logs\Player-0.log"
t = open(path, encoding="utf-8", errors="ignore").read()

# намерения: ищем кортеж целиком
ints = re.findall(r"намерение=\(([-\d\.]+),([-\d\.]+),([-\d\.]+),([-\d\.]+)\)", t)
if ints:
    ix = [float(a) for a, b, c, d in ints]
    iy = [float(b) for a, b, c, d in ints]
    iz = [float(c) for a, b, c, d in ints]
    iw = [float(d) for a, b, c, d in ints]
    n = len(ix)
    print("замеров намерения:", n)
    print("  вес    средн %+.2f  макс|%+.2f|" % (sum(ix)/n, max(ix, key=abs)))
    print("  нога Л средн %.2f  макс %.2f" % (sum(iy)/n, max(iy)))
    print("  нога П средн %.2f  макс %.2f" % (sum(iz)/n, max(iz)))
    print("  вперёд средн %.2f  макс %.2f" % (sum(iw)/n, max(iw)))

m = [float(x.replace(",", ".")) for x in re.findall(r"метров=([-\d,\.]+)", t)]
if m:
    print("метров: макс %.2f  средн %.3f" % (max(m), sum(m)/len(m)))

w = [int(x) for x in re.findall(r"столбиков=(\d+)", t)]
if w:
    print("столбиков макс:", max(w))

falls = re.findall(r"ПАДЕНИЕ на ([\d,]+) с", t)
if falls:
    ts = [float(x.replace(",", ".")) for x in falls]
    print("падений %d: средн %.2f с, макс %.2f с" % (len(ts), sum(ts)/len(ts), max(ts)))

# сколько эпизодов дожило до таймаута 30 с (нет таких логов — считаем по отсутствию падения)
print("всего CORTEX строк:", len(re.findall(r"\[CORTEX\]", t)))
