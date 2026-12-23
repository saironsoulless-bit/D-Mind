p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\reward_track.py"
s=open(p,encoding="utf-8").read()
s=s.replace('W_TRACK = 0.65\nW_VEL = 0.12\nW_ALIVE = 0.02\nW_TILT = 0.05\nW_FOOT = 0.05\nW_JERK = 0.01',
'W_TRACK = 0.65\nW_VEL = 0.12\nW_ALIVE = 0.02\nW_TILT = 0.05\nW_FOOT = 0.05\nW_JERK = 0.01\nW_ROOT_POS = 0.15\nW_ROOT_VEL = 0.15\nSIGMA_RP = 0.10\nSIGMA_RV = 0.50')
s=s.replace('               root_vel=None, ref_root_vel=None, alive=True):',
'               root_vel=None, ref_root_vel=None, alive=True, root_pos=None, ref_root_pos=None):')
s=s.replace('''    r_alive = 1.0 if (alive and e_pos < ALIVE_MPJPE) else 0.0
    r_tilt = float(max(0.0, 1.0 - abs(tilt_deg) / TILT_MAX))
    r_foot = float(np.exp(-(np.asarray(foot_clear_err, float) ** 2).mean() / (2 * FOOT_SIGMA ** 2)))''',
'''    g = gate  # все shaping-термы гейчатся качеством трекинга (нельзя жить «стоя без трекинга»)
    r_alive = (1.0 if (alive and e_pos < ALIVE_MPJPE) else 0.0)
    r_tilt = float(max(0.0, 1.0 - abs(tilt_deg) / TILT_MAX)) * g
    r_foot = float(np.exp(-(np.asarray(foot_clear_err, float) ** 2).mean() / (2 * FOOT_SIGMA ** 2))) * g
    if root_pos is not None and ref_root_pos is not None:
        dp = np.asarray(root_pos, float) - np.asarray(ref_root_pos, float)
        r_root_pos = float(np.exp(-float(dp @ dp) / (2 * SIGMA_RP ** 2)))
    else:
        r_root_pos = 0.0
    if root_vel is not None and ref_root_vel is not None:
        dv = np.asarray(root_vel[:3], float) - np.asarray(ref_root_vel[:3], float)
        r_root_vel = float(np.exp(-float(dv @ dv) / (2 * SIGMA_RV ** 2)))
    else:
        r_root_vel = 0.0''')
s=s.replace('''    return {"e_pos": e_pos, "e_rot": e_rot, "r_pos": r_pos, "r_rot": r_rot, "r_rot_raw": r_rot_raw, "gate": gate, "r_vel": r_vel,
            "r_alive": r_alive, "r_tilt": r_tilt, "r_foot": r_foot, "r_jerk": r_jerk}''',
'''    return {"e_pos": e_pos, "e_rot": e_rot, "r_pos": r_pos, "r_rot": r_rot, "r_rot_raw": r_rot_raw, "gate": gate,
            "r_vel": r_vel, "r_alive": r_alive, "r_tilt": r_tilt, "r_foot": r_foot, "r_jerk": r_jerk,
            "r_root_pos": r_root_pos, "r_root_vel": r_root_vel}''')
s=s.replace('''    return (W_TRACK * (c["r_pos"] + c["r_rot"]) + W_VEL * c["r_vel"] + W_ALIVE * c["r_alive"]
            + W_TILT * c["r_tilt"] + W_FOOT * c["r_foot"] - W_JERK * c["r_jerk"])''',
'''    return (W_TRACK * (c["r_pos"] + c["r_rot"]) + W_VEL * c["r_vel"] + W_ALIVE * c["r_alive"]
            + W_TILT * c["r_tilt"] + W_FOOT * c["r_foot"] - W_JERK * c["r_jerk"]
            + W_ROOT_POS * c.get("r_root_pos", 0.0) + W_ROOT_VEL * c.get("r_root_vel", 0.0))''')
open(p,"w",encoding="utf-8").write(s); print("reward: root pos/vel + gated shaping")
