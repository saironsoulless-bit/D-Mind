import re, sys, os

path = sys.argv[1] if len(sys.argv) > 1 else r"C:\SAIRON\results\roxy_s1final\run_logs\Player-0.log"
if not os.path.exists(path):
    print("нет лога:", path)
    raise SystemExit

txt = open(path, encoding="utf-8", errors="ignore").read()

def nums(pattern):
    return [float(x.replace(",", ".")) for x in re.findall(pattern, txt)]

pose = nums(r"pose=([\d,\.]+)")
height = nums(r"height=([\d,\.]+)")
knee = nums(r"колено=([\d,\.]+)")
jit = nums(r"средняяДельта=([\d,\.]+)")
up = len(re.findall(r"стопаВверх=да", txt))
allm = len(re.findall(r"\[MARCH\]", txt))
falls = len(re.findall(r"\[FALL\]", txt))
times = nums(r"упал на ([\d,]+) с")

print("MARCH замеров:", allm)
if allm:
    print("  стопа вверх: %d (%.0f%%)" % (up, 100.0 * up / allm))
if pose:
    print("  pose: средн %.3f  макс %.3f" % (sum(pose) / len(pose), max(pose)))
if height:
    print("  height: средн %.3f  мин %.3f" % (sum(height) / len(height), min(height)))
if knee:
    print("  колено: средн %.1f°  макс %.1f°" % (sum(knee) / len(knee), max(knee)))
if jit:
    print("  резкость команд: %.4f (было 0.376)" % (sum(jit) / len(jit)))
print("падений:", falls)
if times:
    print("  время до падения: средн %.2f с  макс %.2f с" % (sum(times) / len(times), max(times)))
