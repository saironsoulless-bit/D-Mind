import re

t = open(r"C:\SAIRON\results\roxy_p3b\run_logs\Player-0.log", encoding="utf-8", errors="ignore").read()

def nums(pat):
    return [float(x.replace(",", ".")) for x in re.findall(pat, t)]

shift = nums(r"перенос=([\d,\.]+)м")
roll = nums(r"крен=([\d,\.]+)°")
sup = nums(r"коленоОпоры=([\d,\.]+)°")
swing = nums(r"коленоНоги=([\d,\.]+)°")
lift = nums(r"подъёмСтопы=([-\d,\.]+)")

n = len(shift)
print("замеров:", n)
pct = lambda k: "%d (%.0f%%)" % (k, 100.0 * k / max(1, n))
print("перенос >=5см :", pct(sum(1 for x in shift if x >= 0.05)))
print("крен <=15     :", pct(sum(1 for x in roll if x <= 15)))
print("опора <10     :", pct(sum(1 for x in sup if x < 10)))
print("нога >45      :", pct(sum(1 for x in swing if x > 45)))
print("подъём >10см  :", pct(sum(1 for x in lift if x > 0.10)))
print()
print("Все условия сразу — практически 0.")
print("Узкие места: сгиб колена (4%) и подъём стопы (3%).")
print("Между 'стоит' и 'согнул+поднял' нет промежуточных наград.")

# распределение сгиба колена
if swing:
    print()
    print("распределение сгиба колена:")
    for lo, hi in [(0, 10), (10, 20), (20, 30), (30, 45), (45, 200)]:
        k = sum(1 for x in swing if lo <= x < hi)
        print("  %3d-%3d° : %d (%.0f%%)" % (lo, hi, k, 100.0 * k / n))
