"""test_reward_track.py — юнит-тесты reward v2 (до обучения)."""
import numpy as np
import reward_track as R

ok = 0; fail = []
def chk(name, cond, extra=""):
    global ok
    if cond: ok += 1
    else: fail.append(name + " " + str(extra))

q0 = np.array([[1.0, 0, 0, 0]] * 21)
p0 = np.zeros((21, 3))
v0 = np.zeros(6)
c = R.components(p0, p0, q0, q0, 0.0, [0.0, 0.0], np.zeros(48), np.zeros(48), v0, v0)
chk("perfect pos", abs(c["r_pos"] - 1) < 1e-9, c["r_pos"])
chk("perfect rot", abs(c["r_rot"] - 1) < 1e-9, c["r_rot"])
chk("perfect vel", abs(c["r_vel"] - 1) < 1e-9, c["r_vel"])
chk("alive 1 at e=0", c["r_alive"] == 1.0)
chk("tilt 1", abs(c["r_tilt"] - 1) < 1e-9)
chk("foot 1", abs(c["r_foot"] - 1) < 1e-9)
chk("jerk 0", abs(c["r_jerk"]) < 1e-12)
tot0 = R.total(c)
chk("total>0", tot0 > 0, tot0)

prev = 1.1
for d in (0.02, 0.05, 0.1, 0.2, 0.4):
    pp = p0.copy(); pp[:, 0] = d
    cc = R.components(pp, p0, q0, q0, 0.0, [0, 0], np.zeros(48), np.zeros(48), v0, v0)
    chk("pos mono d=%.2f" % d, cc["r_pos"] < prev, (d, cc["r_pos"], prev)); prev = cc["r_pos"]

ang = np.pi / 2
q90 = np.array([[np.cos(ang / 2), np.sin(ang / 2), 0, 0]] * 21)
c90 = R.components(p0, p0, q90, q0, 0.0, [0, 0], np.zeros(48), np.zeros(48), v0, v0)
chk("rot 90deg", c90["r_rot"] < 0.3, c90["r_rot"])
chk("quat_angle 90", abs(np.degrees(R.quat_angle(q90, q0)[0]) - 90) < 1e-6)

# velocity: при расхождении скоростей r_vel падает
vv = np.array([1.0, 0, 0, 0, 0, 0])
cv = R.components(p0, p0, q0, q0, 0.0, [0, 0], np.zeros(48), np.zeros(48), vv, v0)
chk("vel err -> r_vel<1", cv["r_vel"] < 0.2, cv["r_vel"])
cv2 = R.components(p0, p0, q0, q0, 0.0, [0, 0], np.zeros(48), np.zeros(48), vv, vv)
chk("vel equal -> 1", abs(cv2["r_vel"] - 1) < 1e-9)

# tilt
ct = R.components(p0, p0, q0, q0, 30.0, [0, 0], np.zeros(48), np.zeros(48), v0, v0)
chk("tilt 30 -> 0.5", abs(ct["r_tilt"] - 0.5) < 1e-9)
ct2 = R.components(p0, p0, q0, q0, 90.0, [0, 0], np.zeros(48), np.zeros(48), v0, v0)
chk("tilt 90 -> 0", abs(ct2["r_tilt"]) < 1e-9)

# foot
cf = R.components(p0, p0, q0, q0, 0.0, [0.1, 0.1], np.zeros(48), np.zeros(48), v0, v0)
chk("foot err 0.1 < 0.2", 0 < cf["r_foot"] < 0.2, cf["r_foot"])

# jerk
cj = R.components(p0, p0, q0, q0, 0.0, [0, 0], np.ones(48), np.zeros(48), v0, v0)
chk("jerk > 0", cj["r_jerk"] > 0.99); chk("total jerk less", R.total(cj) < tot0)

# alive=0
ca = R.components(p0, p0, q0, q0, 0.0, [0, 0], np.zeros(48), np.zeros(48), v0, v0, alive=False)
chk("dead less", R.total(ca) < tot0 - 0.01, (R.total(ca), tot0))

# --- ключевой тест: «читер» (стоит на месте, референс ушёл) ---
cheat_v = np.array([0, 0, 0, 0, 0, 0]); ref_v = np.array([2.0, 0, 0, 0, 0, 0])
big = p0.copy(); big[:, 1] = 1.0
cbig = R.components(big, p0, q0, q0, 60.0, [0, 0], np.zeros(48), np.zeros(48), cheat_v, ref_v,
                    root_pos=np.zeros(3), ref_root_pos=np.array([0.0, 0.0, 1.0]))
tbig = R.total(cbig)
chk("CHEAT: MPJPE=1m total<0.05", tbig < 0.05, tbig)
chk("alive_cond=0 at MPJPE>0.5", cbig["r_alive"] == 0.0)
chk("r_pos ~0 at 1m", cbig["r_pos"] < 1e-3)
# и при MPJPE 0.6 (выше порога)
big2 = p0.copy(); big2[:, 1] = 0.6
cbig2 = R.components(big2, p0, q0, q0, 60.0, [0, 0], np.zeros(48), np.zeros(48), cheat_v, ref_v,
                     root_pos=np.zeros(3), ref_root_pos=np.array([0.0, 0.0, 1.0]))
chk("alive_cond=0 at 0.6m", cbig2["r_alive"] == 0.0)
chk("CHEAT: MPJPE=0.6m total<0.05", R.total(cbig2) < 0.05, R.total(cbig2))

# веса по ТЗ
chk("w_track in 0.5..0.7", 0.5 <= R.W_TRACK <= 0.7, R.W_TRACK)
chk("w_alive <= 0.05", R.W_ALIVE <= 0.05 + 1e-12)


# --- критерии ТЗ (численно) ---
for mm in (1.0, 1.2):
    bp = p0.copy(); bp[:, 1] = mm
    cb = R.components(bp, p0, q0, q0, 30.0, [0, 0], np.zeros(48), np.zeros(48),
                      np.zeros(6), np.array([2.0, 0, 0, 0, 0, 0]),
                      root_pos=np.zeros(3), ref_root_pos=np.array([0.0, 0.0, 1.0]))
    tb = R.total(cb)
    chk("CHEAT: MPJPE=%.1f -> total<0.05" % mm, tb < 0.05, round(tb, 4))
bp = p0.copy(); bp[:, 1] = 0.1
cb = R.components(bp, p0, q0, q0, 10.0, [0.02, 0.02], np.zeros(48), np.zeros(48), v0, v0)
tb = R.total(cb)
chk("TREND: MPJPE=0.1 -> total>0.7", tb > 0.7, round(tb, 4))
print("reward at MPJPE 0.1: %.3f ; at 1.0: %.3f ; at 1.2: %.3f" % (
    R.total(R.components(np.stack([np.array([0,0.1,0])]*21), p0, q0, q0, 10.0, [0.02,0.02], np.zeros(48), np.zeros(48), v0, v0)),
    R.total(R.components(np.stack([np.array([0,1.0,0])]*21), p0, q0, q0, 30.0, [0,0], np.zeros(48), np.zeros(48), v0, v0)),
    R.total(R.components(np.stack([np.array([0,1.2,0])]*21), p0, q0, q0, 30.0, [0,0], np.zeros(48), np.zeros(48), v0, v0))))

print("PASS %d / %d" % (ok, ok + len(fail)))
if fail:
    print("FAILED:", fail); raise SystemExit(1)
