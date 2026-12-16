"""НОЧНОЙ СУПЕРВИЗОР ROXY v2.

Что учтено из провалов предыдущей версии:
  1. Порт 5004 остаётся занятым после падения -> перед каждым запуском
     жёстко убиваем RoxyTrain и ждём освобождения порта.
  2. mlagents-learn пишет в stderr трейсбек, но процесс может жить —
     следим и за логами, и за процессом.
  3. Resume: продолжаем с последнего чекпоинта run'а, а не с нуля.
  4. Каждые 50k — диагностика в файл. Пишем время эпизодов, награду.
  5. Не больше 3 аварий подряд.
"""
import os, sys, time, glob, json, re, subprocess, socket
from datetime import datetime

ROOT = r"C:\SAIRON"
ENV = os.path.join(ROOT, "_mlagents_env", "Scripts", "mlagents-learn.exe")
PLAYER = os.path.join(ROOT, "Roxy", "Stage19_Train", "RoxyTrain.exe")
CFG = os.path.join(ROOT, "Roxy", "config", "roxy_walk_night.yaml")
RESULTS = os.path.join(ROOT, "results")
RUN = "roxy_night"
NIGHT = os.path.join(ROOT, "Roxy", "Docs", "night")
os.makedirs(NIGHT, exist_ok=True)

MAX_RESTARTS = 3
DIAG_EVERY = 50_000
LOG = os.path.join(NIGHT, "run.log")


def log(m):
    line = f"[{datetime.now():%H:%M:%S}] {m}"
    print(line, flush=True)
    with open(LOG, "a", encoding="utf-8") as f:
        f.write(line + "\n")


def port_free(port=5004, tries=60):
    for _ in range(tries):
        s = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
        s.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
        try:
            s.bind(("127.0.0.1", port))
            s.close()
            return True
        except OSError:
            s.close()
            time.sleep(1)
    return False


def cleanup():
    subprocess.run(["taskkill", "/F", "/IM", "RoxyTrain.exe"], capture_output=True)
    time.sleep(2)
    ok = port_free(5004, 40)
    log(f"порт 5004 освобождён: {ok}")
    return ok


def latest_ckpt():
    fs = glob.glob(os.path.join(RESULTS, RUN, "RoxyAgent", "*.onnx"))
    if not fs:
        return None, 0
    def n(p):
        m = re.search(r"-(\d+)\.onnx$", os.path.basename(p))
        return int(m.group(1)) if m else -1
    best = max(fs, key=n)
    return best, n(best)


def tb(tag):
    try:
        from tensorboard.backend.event_processing.event_accumulator import EventAccumulator
        fs = glob.glob(os.path.join(RESULTS, RUN, "RoxyAgent", "events*"))
        if not fs:
            return []
        ea = EventAccumulator(max(fs), size_guidance={"scalars": 0})
        ea.Reload()
        if tag in ea.Tags()["scalars"]:
            return [(s.step, s.value) for s in ea.Scalars(tag)]
    except Exception:
        pass
    return []


def episode_stats():
    p = os.path.join(RESULTS, RUN, "run_logs", "Player-0.log")
    if not os.path.exists(p):
        return {}
    t = open(p, encoding="utf-8", errors="ignore").read()
    times = [float(x.replace(",", ".")) for x in re.findall(r"на ([\d,]+) с", t)]
    wps = [int(x) for x in re.findall(r"столбиков (\d+)/", t)]
    return {
        "falls": len(re.findall(r"\[FALL\]", t)),
        "alive": len(re.findall(r"\[ALIVE\] эпизод", t)),
        "max_time": round(max(times), 2) if times else None,
        "mean_time": round(sum(times) / len(times), 2) if times else None,
        "last100_mean": round(sum(times[-100:]) / len(times[-100:]), 2) if len(times) >= 10 else None,
        "max_wp": max(wps) if wps else 0,
    }


def diagnose(step):
    rew = tb("Environment/Cumulative Reward")
    el = tb("Environment/Episode Length")
    ep = episode_stats()
    d = {
        "step": step,
        "time": datetime.now().isoformat(timespec="seconds"),
        "reward": round(rew[-1][1], 3) if rew else None,
        "episode_len": round(el[-1][1], 1) if el else None,
        "episode": ep,
    }
    with open(os.path.join(NIGHT, f"diag_{step:07d}.json"), "w", encoding="utf-8") as f:
        json.dump(d, f, ensure_ascii=False, indent=2)
    with open(os.path.join(NIGHT, "latest.json"), "w", encoding="utf-8") as f:
        json.dump(d, f, ensure_ascii=False, indent=2)
    log(f"ДИАГ {step}: награда {d['reward']}, эпизод {d['episode_len']}, "
        f"время средн {ep.get('mean_time')} макс {ep.get('max_time')}, "
        f"столбиков {ep.get('max_wp')}")


def run(start_step, ckpt):
    extra = ["--no-graphics", "--timeout-wait=300", "--seed=424242"]
    if ckpt:
        # продолжаем тот же run с чекпоинта
        extra += ["--resume", "--force"]
    else:
        extra += ["--force"]

    args = [ENV, CFG, f"--run-id={RUN}", f"--env={PLAYER}"] + extra
    log(f"ЗАПУСК шаг={start_step} resume={bool(ckpt)}")
    out = os.path.join(NIGHT, "train.out")
    err = os.path.join(NIGHT, "train.err")
    with open(out, "a", encoding="utf-8") as o, open(err, "a", encoding="utf-8") as e:
        p = subprocess.Popen(args, stdout=o, stderr=e, cwd=ROOT)

    last = 0
    while p.poll() is None:
        step = start_step
        try:
            txt = open(out, encoding="utf-8", errors="ignore").read()
            ss = [int(x) for x in re.findall(r"Step: (\d+)\.", txt)]
            if ss:
                step = max(ss)
        except Exception:
            pass
        if step - last >= DIAG_EVERY:
            last = (step // DIAG_EVERY) * DIAG_EVERY
            diagnose(last)
        time.sleep(20)

    log(f"процесс вышел с кодом {p.returncode}")
    return p.returncode == 0


def main():
    log("=" * 50)
    log("СУПЕРВИЗОР v2 СТАРТ")
    fails = 0
    while fails < MAX_RESTARTS:
        if not cleanup():
            log("порт не освободился — стоп")
            break
        ck, st = latest_ckpt()
        log(f"чекпоинт: {os.path.basename(ck) if ck else 'нет'} (шаг {st})")
        ok = run(st, ck)
        diagnose(0)
        if ok:
            log("завершено штатно")
            break
        fails += 1
        log(f"авария {fails}/{MAX_RESTARTS}")
        time.sleep(10)
    cleanup()
    log("СУПЕРВИЗОР ОСТАНОВЛЕН")


if __name__ == "__main__":
    main()
