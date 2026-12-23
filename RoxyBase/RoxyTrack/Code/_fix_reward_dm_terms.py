p=r"reward_dm.py"
s=open(p,encoding="utf-8").read()

# 1) вернуть в dict недостающие ключи
old_ret = '''            "r_v": r_v, "r_ee": r_ee, "r_com": r_com, "r_alive": r_alive, "r_tilt": r_tilt, "r_foot": r_foot,
            "r_jerk": r_jerk, "lam_reg": float(lam_reg)}'''
new_ret = '''            "r_v": r_v, "r_ee": r_ee, "r_com": r_com, "r_alive": r_alive, "r_tilt": r_tilt, "r_foot": r_foot,
            "r_jerk": r_jerk, "lam_reg": float(lam_reg),
            "r_root_pos": r_root_pos, "r_root_vel": r_root_vel, "r_cp": r_cp, "r_contact": r_contact,
            "flight_pen": flight_pen}'''
assert old_ret in s; s=s.replace(old_ret,new_ret)

# 2) вычислить root-термы и CP/contact/flight в components (их сейчас нет в возвращаемом словаре)
old_cp = '''    if cp_err is not None:'''
new_cp = '''    if root_pos is not None and ref_root_pos is not None:
        _dp = np.asarray(root_pos, float) - np.asarray(ref_root_pos, float)
        r_root_pos = float(np.exp(-(_dp @ _dp) / (2 * 0.10 ** 2)))
    else:
        r_root_pos = 0.0
    r_root_vel = float(np.exp(-(dv @ dv) / (2 * 0.50 ** 2))) if (root_vel is not None and ref_root_vel is not None) else 0.0
    if cp_err is not None:'''
assert old_cp in s; s=s.replace(old_cp,new_cp,1)

# 3) total(): добавить все термы
old_tot = '''def total(c):
    return (W_POSE * c["r_pose"] + W_VEL * c["r_v"] + W_EE * c["r_ee"] + W_COM * c["r_com"]
            + W_ALIVE * c["r_alive"] + float(c.get("lam_reg", 1.0)) * (W_TILT * c["r_tilt"] + W_FOOT * c["r_foot"] - W_JERK * c["r_jerk"]))'''
new_tot = '''def total(c):
    reg = float(c.get("lam_reg", 1.0)) * (W_TILT * c["r_tilt"] + W_FOOT * c["r_foot"] - W_JERK * c["r_jerk"])
    track = (W_POSE * c["r_pose"] + W_VEL * c["r_v"] + W_EE * c["r_ee"] + W_COM * c["r_com"]
             + 0.15 * c.get("r_root_pos", 0.0) + 0.15 * c.get("r_root_vel", 0.0)
             + W_CP * c.get("r_cp", 0.0) + W_CONTACT * c.get("r_contact", 0.0)
             - W_FLIGHT * c.get("flight_pen", 0.0))
    return track + W_ALIVE * c["r_alive"] + reg'''
assert old_tot in s; s=s.replace(old_tot,new_tot)
open(p,"w",encoding="utf-8").write(s); print("reward_dm fixed: root, cp, contact, flight now in total()")
