"""НОЧНОЙ СУПЕРВИЗОР ОБУЧЕНИЯ ROXY.

Запускает mlagents-learn, следит за прогрессом, каждые N шагов пишет
диагностику, при падении перезапускает с последнего чекпоинта,
останавливается по лимиту шагов или после 3 аварий подряд.

Всё пишет в C:\\SAIRON\\Roxy\\Docs\\night\\ — логи, сводка, история.
"""
import os, sys, time, glob, json, re, subprocess, signal
from datetime import datetime

ROOT = r"C:\SAIRON"
ENV = os.path.join(ROOT, "_mlagents_env", "Scripts", "mlagents-learn.exe")
CONFIG = os.path.join(ROOT, "Roxy", "config", "roxy_walk_night.yaml")
RESULTS = os.path.join(ROOT, "results")
NIGHT = os.path.join(ROOT, "Roxy", "Docs", "night")
os.makedirs(NIGHT, exist_ok=True)

RUN_ID = "roxy_night"
MAX_STEPS = 1_000_000
DIAG_EVERY = 50_000
MAX_RESTARTS = 3

supervisor_log = os.path.join(NIGHT, "supervisor.log")
train_log = os.path.join(NIGHT, "train.out")
err_log = os.path.join(NIGHT, "train.err")
summary_path = os.path.join(NIGHT, "summary.json")


def log(msg):
    line = f"[{datetime.now():%H:%M:%S}] {msg}"
    print(line, flush=True)
    with open(supervisor_log, "a", encoding="utf-8") as f:
        f.write(line + "\n")


def latest_checkpoint():
    pat = os.path.join(RESULTS, RUN_ID, "RoxyAgent", "RoxyAgent-*.onnx")
    files = glob.glob(pat)
    if not files:
        return None
    def num(p):
        m = re.search(r"RoxyAgent-(\d+)\.onnx", os.path.basename(p))
        return int(m.group(1)) if m else -1
    return max(files, key=num)


def tb_scalars(tag):
    """Читает скаляр из TensorBoard."""
    try:
        from tensorboard.backend.event_processing.event_accumulator import EventAccumulator
        files = glob.glob(os.path.join(RESULTS, RUN_ID, "RoxyAgent", "events*"))
        if not files:
            return []
        ea = EventAccumulator(max(files), size_guidance={"scalars": 0})
        ea.Reload()
        if tag in ea.Tags()["scalars"]:
            return [(s.step, s.value) for s in ea.Scalars(tag)]
    except Exception as e:
        log(f"TB ошибка {tag}: {e}")
    return []


def player_events():
    """Считает столбики из лога плеера тренера."""
    p = os.path.join(RESULTS, RUN_ID, "run_logs", "Player-0.log")
    out = {"waypoints": [], "falls": 0, "alive": 0}
    if not os.path.exists(p):
        return out
    try:
        txt = open(p, encoding="utf-8", errors="ignore").read()
        out["waypoints"] = [int(m) for m in re.findall(r"пройдено (\d+)/\d+", txt)]
        out["falls"] = len(re.findall(r"\[FALL\]", txt))
        out["alive"] = len(re.findall(r"\[ALIVE\]", txt))
    except Exception as e:
        log(f"лог плеера: {e}")
    return out


def diagnose(step):
    rew = tb_scalars("Environment/Cumulative Reward")
    ln = tb_scalars("Environment/Episode Length")
    ev = player_events()

    recent_rew = [v for s, v in rew if s >= step - 100_000]
    recent_len = [v for s, v in ln if s >= step - 100_000]
    wp = ev["waypoints"][-50:]

    d = {
        "step": step,
        "time": datetime.now().isoformat(timespec="seconds"),
        "reward_last": round(rew[-1][1], 3) if rew else None,
        "reward_recent_mean": round(sum(recent_rew) / len(recent_rew), 3) if recent_rew else None,
        "episode_len_recent_mean": round(sum(recent_len) / len(recent_len), 2) if recent_len else None,
        "waypoints_max": max(wp) if wp else 0,
        "waypoints_mean": round(sum(wp) / len(wp), 2) if wp else 0,
        "falls": ev["falls"],
        "alive": ev["alive"],
    }

    # --- автоматические выводы ---
    issues = []
    if d["reward_recent_mean"] is not None and rew:
        # плато: нет роста за последние 100k
        older = [v for s, v in rew if step - 200_000 <= s < step - 100_000]
        if older and recent_rew:
            grow = (sum(recent_rew) / len(recent_rew)) - (sum(older) / len(older))
            d["reward_growth_100k"] = round(grow, 4)
            if abs(grow) < 0.02:
                issues.append("ПЛАТО: награда не растёт за 100k")
    if d["waypoints_max"] == 0 and step >= 100_000:
        issues.append("НОЛЬ СТОЛБИКОВ: прогресс не доходит")
    if d["falls"] > 0 and d["alive"] == 0 and step >= 50_000:
        issues.append("ПАДАЕТ ВСЕГДА: не доживает до таймаута")
    if d["episode_len_recent_mean"] and d["episode_len_recent_mean"] > 590:
        issues.append("СТАТУЯ: эпизод упирается в таймаут")

    d["issues"] = issues
    with open(os.path.join(NIGHT, f"diag_{step:07d}.json"), "w", encoding="utf-8") as f:
        json.dump(d, f, ensure_ascii=False, indent=2)
    with open(summary_path, "w", encoding="utf-8") as f:
        json.dump(d, f, ensure_ascii=False, indent=2)

    log(f"ДИАГНОСТИКА {step}: награда {d['reward_recent_mean']}, "
        f"эпизод {d['episode_len_recent_mean']}, столбиков макс {d['waypoints_max']}, "
        f"падений {d['falls']}")
    for i in issues:
        log(f"  ! {i}")
    return d


def kill_stale():
    for name in ("RoxyTrain",):
        subprocess.run(["taskkill", "/F", "/IM", f"{name}.exe"],
                       capture_output=True, text=True)


def run_once(start_step):
    """Один запуск обучения. Возвращает True, если дошло до конца."""
    args = [
        ENV, CONFIG,
        f"--run-id={RUN_ID}",
        f"--env={os.path.join(ROOT, 'Roxy', 'Stage19_Train', 'RoxyTrain.exe')}",
        "--no-graphics",
        "--timeout-wait=300",
        "--seed=424242",
    ]
    if start_step > 0:
        args += ["--resume", "--force"]

    log(f"ЗАПУСК (resume={start_step > 0}): {' '.join(args[:3])} ...")
    with open(train_log, "a", encoding="utf-8") as out, open(err_log, "a", encoding="utf-8") as err:
        proc = subprocess.Popen(args, stdout=out, stderr=err, cwd=ROOT)

    last_diag = start_step
    t0 = time.time()

    while True:
        if proc.poll() is not None:
            log(f"процесс завершился, код {proc.returncode}")
            if proc.returncode == 0:
                return True
            # ошибка — сообщаем наверх
            return False

        # прогресс из лога
        step = start_step
        try:
            txt = open(train_log, encoding="utf-8", errors="ignore").read()
            steps = [int(m) for m in re.findall(r"Step: (\d+)\.", txt)]
            if steps:
                step = max(steps)
        except Exception:
            pass

        if step - last_diag >= DIAG_EVERY:
            last_diag = (step // DIAG_EVERY) * DIAG_EVERY
            diagnose(last_diag)

        if step >= MAX_STEPS:
            log(f"достигнут лимит {MAX_STEPS}, останавливаю")
            proc.send_signal(signal.CTRL_BREAK_EVENT)
            try:
                proc.wait(timeout=60)
            except Exception:
                proc.kill()
            return True

        time.sleep(20)


def main():
    log("=" * 60)
    log("НОЧНОЙ СУПЕРВИЗОР СТАРТ")
    log(f"лимит {MAX_STEPS} шагов, диагностика каждые {DIAG_EVERY}")
    kill_stale()

    restarts = 0
    while restarts < MAX_RESTARTS:
        ck = latest_checkpoint()
        start = 0
        if ck:
            m = re.search(r"RoxyAgent-(\d+)\.onnx", os.path.basename(ck))
            start = int(m.group(1)) if m else 0
        log(f"продолжаю с чекпоинта {ck} (шаг {start})")

        ok = run_once(start)
        if ok:
            log("обучение завершено штатно")
            break
        restarts += 1
        log(f"АВАРИЯ #{restarts} из {MAX_RESTARTS}")
        kill_stale()
        time.sleep(15)

    kill_stale()
    log("СУПЕРВИЗОР ЗАВЕРШЁН")
    diagnose(0)


if __name__ == "__main__":
    main()
