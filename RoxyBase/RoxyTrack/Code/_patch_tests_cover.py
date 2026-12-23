p=r"test_reward_dm.py"
s=open(p,encoding="utf-8").read()
add = '''

# ================= ОБЯЗАТЕЛЬНЫЕ ТЕСТЫ ПРОТИВ SILENT BUG =================
# (1) покрытие ключей: все термы, которые считаются, ОБЯЗАНЫ быть в dict
EXPECTED_KEYS = {"e_pos", "e_rot", "r_pose", "r_pos", "r_rot", "gate", "r_v", "r_ee", "r_com",
                 "r_alive", "r_tilt", "r_foot", "r_jerk", "lam_reg",
                 "r_root_pos", "r_root_vel", "r_cp", "r_contact", "flight_pen"}
missing = EXPECTED_KEYS - set(c.keys())
extra = set(c.keys()) - EXPECTED_KEYS
chk("keys: нет пропущенных термов", not missing, missing)
chk("keys: нет неизвестных термов", not extra, extra)

# (2) total() = НЕЗАВИСИМО пересчитанная формула по документированным весам
def expected_total(k):
    reg = k["lam_reg"] * (R.W_TILT * k["r_tilt"] + R.W_FOOT * k["r_foot"] - R.W_JERK * k["r_jerk"])
    track = (R.W_POSE * k["r_pose"] + R.W_VEL * k["r_v"] + R.W_EE * k["r_ee"] + R.W_COM * k["r_com"]
             + 0.15 * k["r_root_pos"] + 0.15 * k["r_root_vel"]
             + R.W_CP * k["r_cp"] + R.W_CONTACT * k["r_contact"] - R.W_FLIGHT * k["flight_pen"])
    return track + R.W_ALIVE * k["r_alive"] + reg
chk("total == формула (perfect)", abs(R.total(c) - expected_total(c)) < 1e-9,
    (R.total(c), expected_total(c)))

# (3) mutation-тест: КАЖДЫЙ терм должен реально влиять на total (иначе он не подключён)
MUT = {
    "r_root_pos": dict(root_pos=np.array([0.6, 0, 0])),
    "r_root_vel": dict(root_vel=np.array([3.0, 0, 0, 0, 0, 0])),
    "r_cp": dict(cp_err=np.array([0.5, 0.5])),
    "r_contact": dict(ncon_pol=0, ncon_ref=6, ncon_err=6.0),
    "r_pose": dict(ref_pos=np.ones((21, 3)) * 0.5),
}
base_total = R.total(c)
for name, override in MUT.items():
    kw = dict(base); kw.update(override)
    if name == "r_pose":
        cc = R.components(np.zeros((21, 3)), kw.pop("ref_pos"), q0, q0, 0, [0, 0], np.zeros(48), np.zeros(48), **kw)
    else:
        cc = R.components(p0, p0, q0, q0, 0, [0, 0], np.zeros(48), np.zeros(48), **kw)
    chk("mutation: %s влияет на total" % name, abs(R.total(cc) - base_total) > 1e-6,
        (R.total(cc), base_total))
    chk("mutation: %s пересчёт совпадает" % name, abs(R.total(cc) - expected_total(cc)) < 1e-9)

# (4) защита от «терм есть, но вес 0»
for nm, w in (("W_POSE", R.W_POSE), ("W_VEL", R.W_VEL), ("W_EE", R.W_EE), ("W_COM", R.W_COM),
              ("W_CP", R.W_CP), ("W_CONTACT", R.W_CONTACT), ("W_FLIGHT", R.W_FLIGHT),
              ("W_ALIVE", R.W_ALIVE), ("W_TILT", R.W_TILT), ("W_FOOT", R.W_FOOT), ("W_JERK", R.W_JERK)):
    chk("вес %s > 0" % nm, w > 0, w)
'''
s=s.replace('print("PASS",ok,"FAIL",fail)', add + '\nprint("PASS",ok,"FAIL",fail)')
open(p,"w",encoding="utf-8").write(s); print("tests added")
