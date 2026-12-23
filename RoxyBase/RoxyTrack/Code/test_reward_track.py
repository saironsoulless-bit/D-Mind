"""test_reward_track.py — юнит-тесты компонент reward (до обучения)."""
import numpy as np
import reward_track as R

ok = 0; fail = []
def chk(name, cond, extra=""):
    global ok
    if cond: ok += 1
    else: fail.append(name + " " + str(extra))

q0 = np.array([[1.0, 0, 0, 0]] * 21)
p0 = np.zeros((21, 3))
c = R.components(p0, p0, q0, q0, 0.0, [0.0, 0.0], np.zeros(48), np.zeros(48))
chk("perfect pos", abs(c["r_pos"] - 1) < 1e-9, c["r_pos"])
chk("perfect rot", abs(c["r_rot"] - 1) < 1e-9, c["r_rot"])
chk("alive 1", c["r_alive"] == 1.0)
chk("tilt 1", abs(c["r_tilt"] - 1) < 1e-9, c["r_tilt"])
chk("foot 1", abs(c["r_foot"] - 1) < 1e-9, c["r_foot"])
chk("jerk 0", abs(c["r_jerk"]) < 1e-12)
tot0 = R.total(c)
chk("total>0", tot0 > 0, tot0)

# монотонность по позиции
prev = 1.1
for d in (0.02, 0.05, 0.1, 0.2, 0.4):
    pp = p0.copy(); pp[:, 0] = d
    cc = R.components(pp, p0, q0, q0, 0.0, [0, 0], np.zeros(48), np.zeros(48))
    chk("pos mono d=%.2f" % d, cc["r_pos"] < prev, (d, cc["r_pos"], prev)); prev = cc["r_pos"]
chk("r_pos in [0,1]", 0 <= prev <= 1)

# поворот на 90° -> r_rot падает
ang = np.pi / 2
q90 = np.array([[np.cos(ang / 2), np.sin(ang / 2), 0, 0]] * 21)
c90 = R.components(p0, p0, q90, q0, 0.0, [0, 0], np.zeros(48), np.zeros(48))
chk("rot 90deg", c90["r_rot"] < 0.3, c90["r_rot"])
chk("quat_angle 90", abs(np.degrees(R.quat_angle(q90, q0)[0]) - 90) < 1e-6, R.quat_angle(q90, q0)[0])
# знак кватерниона не влияет
chk("sign inv", abs(R.quat_angle(-q90, q0)[0] - R.quat_angle(q90, q0)[0]) < 1e-12)

# tilt деградирует
ct = R.components(p0, p0, q0, q0, 30.0, [0, 0], np.zeros(48), np.zeros(48))
chk("tilt 30 -> 0.5", abs(ct["r_tilt"] - 0.5) < 1e-9, ct["r_tilt"])
ct2 = R.components(p0, p0, q0, q0, 90.0, [0, 0], np.zeros(48), np.zeros(48))
chk("tilt 90 -> 0", abs(ct2["r_tilt"]) < 1e-9)

# foot clearance
cf = R.components(p0, p0, q0, q0, 0.0, [0.1, 0.1], np.zeros(48), np.zeros(48))
chk("foot err 0.1 < 1", 0 < cf["r_foot"] < 0.2, cf["r_foot"])

# jerk наказывает
cj = R.components(p0, p0, q0, q0, 0.0, [0, 0], np.ones(48), np.zeros(48))
chk("jerk > 0", cj["r_jerk"] > 0.99, cj["r_jerk"])
chk("total jerk less", R.total(cj) < tot0)

# alive=0 уменьшает
ca = R.components(p0, p0, q0, q0, 0.0, [0, 0], np.zeros(48), np.zeros(48), alive=False)
chk("dead less", R.total(ca) < tot0 - 0.1, (R.total(ca), tot0))

# MPJPE метрика
pm = p0.copy(); pm[:, 1] = 0.1
chk("mpjpe 0.1", abs(R.mpjpe(pm, p0) - 0.1) < 1e-9, R.mpjpe(pm, p0))

print("PASS %d / %d" % (ok, ok + len(fail)))
if fail:
    print("FAILED:", fail)
    raise SystemExit(1)
