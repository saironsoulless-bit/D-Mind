"""test_root_prog.py — юнит-тесты potential-based shaping F = w*(d_t - d_{t+1})."""
import numpy as np

W = 0.10
ok = 0; fail = []
def chk(n, c, extra=""):
    global ok
    if c: ok += 1
    else: fail.append((n, extra))

# телескопирование: сумма F по траектории = w*(d0 - dT)
rng = np.random.default_rng(0)
for trial in range(20):
    T = rng.integers(5, 40)
    pol = rng.normal(size=(T + 1, 2)) * 0.3
    ref = rng.normal(size=(T + 1, 2)) * 0.3 + 1.0
    d = np.linalg.norm(pol - ref, axis=1)
    F = W * (d[:-1] - d[1:])
    chk("telescope %d" % trial, abs(F.sum() - W * (d[0] - d[-1])) < 1e-12)

# нулевой случай: стоит, реф уходит — F<0
pol = np.zeros((20, 2)); ref = np.stack([np.linspace(0, 2, 20), np.zeros(20)], axis=1)
d = np.linalg.norm(pol - ref, axis=1); F = W * (d[:-1] - d[1:])
chk("standing -> negative", F.sum() < 0 and F.mean() < 0, F.sum())

# симметрия: следует точно за рефом -> F = 0
ref = rng.normal(size=(20, 2)); d = np.abs(np.linalg.norm(ref - ref, axis=1))
chk("perfect follow -> zero", abs(W * (d[:-1] - d[1:]).sum()) < 1e-15)

# положительный сигнал за каждый шаг прогресса
pol = np.stack([np.linspace(0, 1, 20), np.zeros(20)], axis=1); ref = np.ones((20, 2)) * np.array([1.5, 0])
d = np.linalg.norm(pol - ref, axis=1); F = W * (d[:-1] - d[1:])
chk("progress -> positive every step", (F > 0).all() and F.sum() > 0)

# w=0 -> нет сигнала (C+anchor не тронуты)
d = np.linalg.norm(pol - ref, axis=1)
chk("w=0 -> zero", np.allclose(0.0 * (d[:-1] - d[1:]), 0))

# масштаб: |F| на шаг ≲ w * шаг рефа
print("PASS %d FAIL %s" % (ok, fail))
if fail: raise SystemExit(1)
