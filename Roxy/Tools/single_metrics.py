import re, sys, os

path = sys.argv[1] if len(sys.argv) > 1 else r"C:\SAIRON\results\roxy_ws2\run_logs\Player-0.log"
if not os.path.exists(path):
    print("нет лога:", path); raise SystemExit

txt = open(path, encoding="utf-8", errors="ignore").read()
lines = re.findall(r"\[SINGLE\][^\n]*", txt)

def nums(pat):
    return [float(x.replace(",", ".")) for x in re.findall(pat, txt)]

hold = nums(r"макс=([\d,\.]+)с")
shift = nums(r"перенос=([\d,\.]+)")
liftL = nums(r"подъёмЛ=([\d,\.]+)")
liftR = nums(r"подъёмП=([\d,\.]+)")
falls = len(re.findall(r"\[FALL\]", txt))

print("замеров:", len(lines))
print("падений:", falls)
if hold:
    print("держание: макс %.2f с, средн %.3f с" % (max(hold), sum(hold)/len(hold)))
if shift:
    print("перенос: средн %.2f, макс %.2f" % (sum(shift)/len(shift), max(shift)))
if liftL or liftR:
    allv = liftL + liftR
    over = [x for x in allv if x > 0.10]
    print("подъём макс: %.3f м" % max(allv))
    print("замеров >10см: %d из %d" % (len(over), len(allv)))
