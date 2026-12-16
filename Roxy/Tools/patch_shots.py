import glob, os

# Найти функция Update и вставить захват кадров через простое редактирование
p = r"C:\SAIRON\Unity\RoxyProject\Assets\Scripts\RoxyCheckpointReport.cs"
src = open(p, encoding="utf-8").read()

if "CaptureScreenshot" in src:
    print("захват кадров уже есть")
    raise SystemExit

# 1. поля
src = src.replace(
    "    float _maxFootDiff;",
    "    float _maxFootDiff;\n    int _shotIdx;\n    float _shotT;",
)

# 2. вставка в Update перед вычислением ce
anchor = "        float ce = _agent.balance != null ? _agent.balance.comError : 0f;"
shot = (
    "        // СНИМКИ ДЛЯ GIF: доказательство, которое можно посмотреть глазами.\n"
    "        _shotT += Time.deltaTime;\n"
    "        if (_shotT >= 0.1f && _shotIdx < 80)\n"
    "        {\n"
    "            _shotT = 0f;\n"
    '            string d = @"C:\\SAIRON\\Roxy\\Docs\\ck_frames";\n'
    "            System.IO.Directory.CreateDirectory(d);\n"
    '            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(d, $"f{_shotIdx:000}.png"));\n'
    "            _shotIdx++;\n"
    "        }\n\n"
)
if anchor not in src:
    print("якорь не найден")
    raise SystemExit

src = src.replace(anchor, shot + anchor, 1)
open(p, "w", encoding="utf-8").write(src)
print("патч применён")
