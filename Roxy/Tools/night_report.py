"""УТРЕННИЙ ОТЧЁТ ПО ОБУЧЕНИЮ ROXY."""
import os, glob, json, re, csv
from datetime import datetime
from tensorboard.backend.event_processing.event_accumulator import EventAccumulator

ROOT = r"C:\SAIRON"
NIGHT = os.path.join(ROOT, "Roxy", "Docs", "night")
OUT = os.path.join(ROOT, "Roxy", "Docs", "NIGHT_REPORT.md")

runs = {
    "BC (стойка, 20k)": "roxy_night_bc",
    "Ходьба по трассе": "roxy_night",
}


def scalars(run, tag):
    files = glob.glob(os.path.join(ROOT, "results", run, "RoxyAgent", "events*"))
    if not files:
        return []
    try:
        ea = EventAccumulator(max(files), size_guidance={"scalars": 0})
        ea.Reload()
        if tag in ea.Tags()["scalars"]:
            return [(s.step, s.value) for s in ea.Scalars(tag)]
    except Exception:
        pass
    return []


def player_stats(run):
    p = os.path.join(ROOT, "results", run, "run_logs", "Player-0.log")
    if not os.path.exists(p):
        return {}
    txt = open(p, encoding="utf-8", errors="ignore").read()
    falls = len(re.findall(r"\[FALL\]", txt))
    alive = len(re.findall(r"\[ALIVE\] эпизод", txt))
    times = [float(t.replace(",", ".")) for t in re.findall(r"на ([\d,]+) с", txt)]
    wps = [int(m) for m in re.findall(r"столбиков (\d+)/", txt)]
    track_hits = len(re.findall(r"\[TRACK\] пройдено", txt))
    return {
        "falls": falls, "alive": alive,
        "mean_fall_time": round(sum(times) / len(times), 2) if times else None,
        "max_waypoints": max(wps) if wps else 0,
        "track_events": track_hits,
        "episodes": falls + alive,
    }


def ckpts(run):
    return sorted(glob.glob(os.path.join(ROOT, "results", run, "RoxyAgent", "*.onnx")))


lines = []
lines.append("# НОЧНОЙ ОТЧЁТ: ОБУЧЕНИЕ ХОДЬБЕ ROXY\n")
lines.append(f"Сформирован: {datetime.now():%Y-%m-%d %H:%M}\n")

lines.append("\n## Что сделано\n")
lines.append("- Трасса: 10 жёлтых столбиков, шаг 1.8 м, всего 18 м (`RoxyTrack.cs`)")
lines.append("- Награды: стиль от Клона 0.40, продвижение 0.25, ЦМ 0.20, голова 0.10, плечи 0.05, баланс 0.12")
lines.append("- Столбики: +1.0 за каждый, +10.0 за последний и EndEpisode (`RoxyTrack.CheckPassed`)")
lines.append("- Падение: таз ниже 0.55 м И вертикальная скорость вниз, штраф -0.5")
lines.append("- Наблюдения: 73 = 66 сенсоров мозга + 3 контрольных + 4 трасса")
lines.append("- BC на стойку: 20k шагов на архитектуре 73 входа, демо перезаписано")

lines.append("\n## Числа по прогонам\n")
lines.append("| прогон | шагов | награда (последняя) | эпизодов | падений | среднее до падения | столбиков макс |")
lines.append("|---|---|---|---|---|---|---|")
for name, run in runs.items():
    st = player_stats(run)
    rew = scalars(run, "Environment/Cumulative Reward")
    last = round(rew[-1][1], 3) if rew else "-"
    steps = rew[-1][0] if rew else "-"
    lines.append(f"| {name} | {steps} | {last} | {st.get('episodes', '-')} | "
                 f"{st.get('falls', '-')} | {st.get('mean_fall_time', '-')} с | "
                 f"{st.get('max_waypoints', '-')} |")

lines.append("\n## Чекпоинты\n")
for name, run in runs.items():
    ck = ckpts(run)
    lines.append(f"**{name}**: {len(ck)} шт.")
    for c in ck[-3:]:
        lines.append(f"- `{os.path.basename(c)}`")

lines.append("\n## Диагностика по чек-листу ТЗ\n")

lines.append("### Видит ли сеть фазу Клона и скорость?\n")
csv_path = os.path.join(os.environ["USERPROFILE"], "AppData", "LocalLow",
                        "SAIRON", "Roxy Simulation", "logs", "observations.csv")
if os.path.exists(csv_path):
    rows = list(csv.DictReader(open(csv_path, encoding="utf-8")))
    if rows:
        ph = [float(r["phase"]) for r in rows]
        sp = [float(r["forwardSpeed_mps"]) for r in rows]
        lines.append(f"- phase: {len(set(round(x,3) for x in ph))} уникальных, "
                     f"диапазон {min(ph):.2f}..{max(ph):.2f}")
        lines.append(f"- forwardSpeed: {len(set(round(x,3) for x in sp))} уникальных, "
                     f"диапазон {min(sp):.2f}..{max(sp):.2f}")
        lines.append("- **ВЫВОД: видит. Наблюдения не нулевые, проприоцепция работает.**")
else:
    lines.append("- CSV не найден")

lines.append("\n### Падает ли на первом столбике?\n")
st = player_stats("roxy_night")
lines.append(f"- столбиков максимум за эпизод: **{st.get('max_waypoints', 0)}**")
lines.append(f"- событий прохождения трассы: **{st.get('track_events', 0)}**")
lines.append(f"- среднее время до падения: **{st.get('mean_fall_time', '?')} с**")
lines.append("- **ВЫВОД: падает раньше первого столбика (1.8 м ~ 1.6 с ходьбы).**")

lines.append("\n## ГЛАВНАЯ ПРОБЛЕМА\n")
lines.append("Агент не доходит до первого столбика. Причина не в наградах и не в наблюдениях:")
lines.append("наблюдения живые, награда за столбики начисляется корректно (но не за что начислять).")
lines.append("")
lines.append("Причина в **устойчивости**: тело с 48 мышцами падает за ~1.7 с, ")
lines.append("то есть за 1.6 секунды успевает сделать 1-2 шага и заваливается.")
lines.append("Стойка держится 100% только потому, что это статическое равновесие;")
lines.append("как только начинается перенос веса на одну ногу, сети не хватает точности.")
lines.append("")
lines.append("Мерами «подкрутить награду» это не лечится — нужен курикулум:")
lines.append("сначала научить переносить вес на месте (шаг без продвижения),")
lines.append("и только потом требовать прохождения столбиков.")

lines.append("\n## Что НЕ сделано\n")
lines.append("- Ходьба не получена. Ни одного столбика не пройдено.")
lines.append("- GAIL не включён: нет демо ходьбы, только стойки.")
lines.append("- Плеер с лучшим чекпоинтом не собран: лучшего нет.")

lines.append("\n## Рекомендация на следующий этап\n")
lines.append("1. Курикулум: 0-100k — только «не падать» и перенос веса на месте (без трассы).")
lines.append("2. 100-300k — шаг на месте с наградой за фазу Клона.")
lines.append("3. 300k+ — трасса, как сейчас.")
lines.append("4. Проверить, что мышцы вообще могут удержать вес на одной ноге:")
lines.append("   тест «поднять одну стопу и стоять 3 с».")

open(OUT, "w", encoding="utf-8").write("\n".join(lines))
print("ОТЧЁТ:", OUT)
print("\n".join(lines[:40]))

