import sys, glob, csv, os
from tensorboard.backend.event_processing.event_accumulator import EventAccumulator

run = sys.argv[1] if len(sys.argv) > 1 else "roxy_walk_300k"
base = rf"C:\SAIRON\results\{run}"

print(f"=== RUN {run} ===")

# --- TensorBoard ---
files = glob.glob(os.path.join(base, "RoxyAgent", "events*"))
if files:
    ea = EventAccumulator(files[0])
    ea.Reload()
    tags = ea.Tags()["scalars"]
    for t in ["Environment/Cumulative Reward", "Environment/Episode Length",
              "Policy/Extrinsic Reward", "Policy/Entropy",
              "Policy/Learning Rate"]:
        if t in tags:
            v = ea.Scalars(t)
            print(f"\n{t}:")
            for s in v:
                print(f"  step={s.step:>7}  {s.value:.4f}")
else:
    print("нет событий TensorBoard")

# --- чекпоинты ---
ck = glob.glob(os.path.join(base, "RoxyAgent", "*.onnx"))
print(f"\nЧЕКПОИНТЫ: {len(ck)}")
for c in sorted(ck):
    print("  ", os.path.basename(c), os.path.getsize(c), "байт")

# --- наблюдения ---
obs = r"C:\Users\Анна\AppData\LocalLow\SAIRON\Roxy Simulation\logs\observations.csv"
if os.path.exists(obs):
    rows = list(csv.DictReader(open(obs, encoding="utf-8")))
    print(f"\nНАБЛЮДЕНИЯ: {len(rows)} строк")
    if rows:
        for n in ["phase", "phase_sin", "forwardSpeed_mps", "comErr_m", "reward_step"]:
            v = [float(r[n]) for r in rows]
            print(f"  {n:18} uniq={len(set(round(x,4) for x in v)):5d} "
                  f"min={min(v):8.3f} max={max(v):8.3f}")
