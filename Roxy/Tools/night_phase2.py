"""ПРАВИЛЬНАЯ ПОСЛЕДОВАТЕЛЬНОСТЬ: BC -> ходьба, с совместимыми размерностями.

ОШИБКА, которую это исправляет:
  Я добавил наблюдения трассы (50 -> 54) ПОСЛЕ прогона BC. Чекпоинт BC
  имел 50 входов, новая сеть 54, поэтому --resume молча не сработал бы
  и обучение началось с нуля — 20k шагов BC пропали.

  Теперь сначала BC пишется на ТЕКУЩЕЙ архитектуре (54 входа), затем
  ходьба продолжается ровно с этого чекпоинта.
"""
import os, sys, time, glob, json, re, subprocess, signal
from datetime import datetime

ROOT = r"C:\SAIRON"
ENV = os.path.join(ROOT, "_mlagents_env", "Scripts", "mlagents-learn.exe")
PLAYER = os.path.join(ROOT, "Roxy", "Stage19_Train", "RoxyTrain.exe")
RESULTS = os.path.join(ROOT, "results")
NIGHT = os.path.join(ROOT, "Roxy", "Docs", "night")
os.makedirs(NIGHT, exist_ok=True)

BC_RUN = "roxy_night_bc"
RUN = "roxy_night"
MAX_STEPS = 1_000_000
DIAG_EVERY = 50_000


def log(msg):
    line = f"[{datetime.now():%H:%M:%S}] {msg}"
    print(line, flush=True)
    with open(os.path.join(NIGHT, "phase2.log"), "a", encoding="utf-8") as f:
        f.write(line + "\n")


def run(cfg, run_id, extra=None, tail=60):
    args = [ENV, cfg, f"--run-id={run_id}", f"--env={PLAYER}",
            "--no-graphics", "--timeout-wait=300", "--seed=424242"]
    if extra:
        args += extra
    log(f"ЗАПУСК {run_id}: {os.path.basename(cfg)} {' '.join(extra or [])}")
    out = os.path.join(NIGHT, f"{run_id}.out")
    err = os.path.join(NIGHT, f"{run_id}.err")
    with open(out, "a", encoding="utf-8") as o, open(err, "a", encoding="utf-8") as e:
        p = subprocess.Popen(args, stdout=o, stderr=e, cwd=ROOT)
        try:
            p.wait(timeout=tail * 3600)
        except Exception:
            p.kill()
        return p.returncode


def latest(run_id):
    files = glob.glob(os.path.join(RESULTS, run_id, "RoxyAgent", "*.onnx"))
    if not files:
        return None
    def num(p):
        m = re.search(r"-(\d+)\.onnx$", os.path.basename(p))
        return int(m.group(1)) if m else -1
    return max(files, key=num)


def main():
    log("=" * 60)
    log("ЭТАП 1: BC на стойку, 20k шагов, архитектура 54 входа")

    # чистый старт: старые прогоны мешают resume
    rc = run(os.path.join(ROOT, "Roxy", "config", "roxy_walk_bc.yaml"), BC_RUN, ["--force"])
    ck = latest(BC_RUN)
    log(f"BC завершён: код {rc}, чекпоинт {ck}")

    if not ck:
        log("BC не дал чекпоинта — продолжаю без него")
        rc = run(os.path.join(ROOT, "Roxy", "config", "roxy_walk_night.yaml"), RUN, ["--force"], tail=12)
    else:
        log(f"ЭТАП 2: ходьба по трассе, продолжаю с {os.path.basename(ck)}")
        rc = run(os.path.join(ROOT, "Roxy", "config", "roxy_walk_night.yaml"), RUN,
                 ["--force", f"--initialize-from={BC_RUN}"], tail=12)

    log(f"ЭТАП 2 завершён: код {rc}")
    log("ЭТАП 3: итоговый отчёт")
    try:
        subprocess.run([sys.executable, os.path.join(ROOT, "Roxy", "Tools", "night_report.py")],
                       cwd=ROOT)
    except Exception as e:
        log(f"отчёт не удался: {e}")
    log("ГОТОВО")


if __name__ == "__main__":
    main()
