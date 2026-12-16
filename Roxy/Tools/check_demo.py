import csv, glob, os, re

# CSV пишется с русской запятой -> разбираем вручную
p = r"C:\SAIRON\Roxy\Docs\demo_driver.csv"
lines = open(p, encoding="utf-8").read().strip().split("\n")[1:]
heights = []
for ln in lines:
    # формат: t,idx,actionLen,fromBrain,pelvisY,steps,brainActive
    # числа с русской запятой: "1,0" / "0,862"
    parts = re.findall(r"-?\d+[,.]\d+|\d+|True|False", ln)
    vals = [x.replace(",", ".") for x in parts]
    try:
        # pelvisY - 5-е число (индекс 4)
        heights.append(float(vals[4]))
    except Exception:
        pass

print("строк разобрано:", len(heights))
if heights:
    print("таз: макс", round(max(heights), 3), "мин", round(min(heights), 3))
    below = sum(1 for x in heights if x < 0.5)
    recov = sum(1 for i in range(1, len(heights)) if heights[i] >= 0.85 and heights[i - 1] < 0.7)
    print("просадок ниже 0.5:", below)
    print("восстановлений к 0.85+:", recov)
    print()
    if recov > 0:
        print(f"ВЫВОД: демо содержит {recov} примеров коррекции — годится для BC")
    else:
        print("ВЫВОД: коррекций нет, демо неполноценно")

print()
print("=== ГДЕ ДЕМО-ФАЙЛЫ ===")
for pat in [
    r"C:\SAIRON\Assets\Demonstrations\*.demo",
    r"C:\SAIRON\Unity\RoxyProject\Assets\Demonstrations\*.demo",
]:
    for f in glob.glob(pat):
        st = os.stat(f)
        print(f"  {f}  {st.st_size} байт  {os.path.getmtime(f):.0f}")
