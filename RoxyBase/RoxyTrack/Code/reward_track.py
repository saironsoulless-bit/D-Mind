"""reward_track.py — motion-tracking reward для PPO (v2, 2026-12-23).

r = w_track*(r_pos + r_rot) + w_vel*r_vel + w_alive*r_alive_cond + w_tilt*r_tilt + w_foot*r_foot - w_jerk*r_jerk
  r_pos  = exp(-MPJPE^2/(2*sigma_pos^2))            sigma_pos = 0.15 м
  r_rot  = exp(-e_rot^2/(2*sigma_rot^2))            sigma_rot = 0.30 рад
  r_vel  = exp(-|v_root-v_ref|^2/(2*sv^2)) * exp(-|w_root-w_ref|^2/(2*sw^2))   (корень: lin + ang vel)
  r_alive_cond = 1 если MPJPE < 0.5 м и не упал, иначе 0   (стояние без трекинга не награждается)
  r_tilt = max(0, 1 - tilt_deg/60)
  r_foot = exp(-mean(err^2)/(2*0.05^2))   err = foot_y - ref_foot_y
  r_jerk = mean((a_t - a_{t-1})^2)
Веса: w_track 0.65, w_vel 0.12, w_alive 0.02, w_tilt 0.05, w_foot 0.05, w_jerk 0.01.
Проверка: при MPJPE=1 м r_pos ~ e^{-50} ~ 0, r_rot <=1, r_vel <=1, alive=0, tilt<=0.05, foot<=0.05 →
максимум ~0.65*1 + 0.12 + 0.05 + 0.05 = 0.87 ... но r_rot тоже падает с ошибкой; тест `check_no_freelunch`.
"""
import numpy as np

W_TRACK = 0.65
W_VEL = 0.12
W_ALIVE = 0.02
W_TILT = 0.05
W_FOOT = 0.05
W_JERK = 0.01
W_ROOT_POS = 0.15
W_ROOT_VEL = 0.15
SIGMA_RP = 0.10
SIGMA_RV = 0.50
SIGMA_POS = 0.15
SIGMA_ROT = 0.30
SIGMA_GATE = 0.25     # rotation-терм гейчится по MPJPE: exp(-e_pos^2/(2*SIGMA_GATE^2))
SIGMA_V = 0.30        # м/с
SIGMA_W = 1.0         # рад/с
ALIVE_MPJPE = 0.50
TILT_MAX = 60.0
FOOT_SIGMA = 0.05


def quat_angle(a, b):
    a = np.asarray(a, float); b = np.asarray(b, float)
    d = np.abs(np.sum(a * b, axis=-1))
    return 2.0 * np.arccos(np.clip(d, -1.0, 1.0))


def mpjpe(pos, ref):
    return float(np.linalg.norm(np.asarray(pos) - np.asarray(ref), axis=-1).mean())


def components(pos, ref_pos, quat, ref_quat, tilt_deg, foot_clear_err, action, prev_action,
               root_vel=None, ref_root_vel=None, alive=True, root_pos=None, ref_root_pos=None):
    e_pos = mpjpe(pos, ref_pos)
    e_rot = float(quat_angle(quat, ref_quat).mean())
    r_pos = float(np.exp(-(e_pos ** 2) / (2 * SIGMA_POS ** 2)))
    r_rot_raw = float(np.exp(-(e_rot ** 2) / (2 * SIGMA_ROT ** 2)))
    gate = float(np.exp(-(e_pos ** 2) / (2 * SIGMA_GATE ** 2)))
    r_rot = r_rot_raw * gate
    if root_vel is not None and ref_root_vel is not None:
        dv = np.asarray(root_vel[:3], float) - np.asarray(ref_root_vel[:3], float)
        dw = np.asarray(root_vel[3:6], float) - np.asarray(ref_root_vel[3:6], float)
        r_vel = float(np.exp(-float(dv @ dv) / (2 * SIGMA_V ** 2)) * np.exp(-float(dw @ dw) / (2 * SIGMA_W ** 2)))
    else:
        r_vel = 0.0
    g = gate  # все shaping-термы гейчатся качеством трекинга (нельзя жить «стоя без трекинга»)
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
        r_root_vel = 0.0
    r_jerk = float(np.mean((np.asarray(action, float) - np.asarray(prev_action, float)) ** 2))
    return {"e_pos": e_pos, "e_rot": e_rot, "r_pos": r_pos, "r_rot": r_rot, "r_rot_raw": r_rot_raw, "gate": gate,
            "r_vel": r_vel, "r_alive": r_alive, "r_tilt": r_tilt, "r_foot": r_foot, "r_jerk": r_jerk,
            "r_root_pos": r_root_pos, "r_root_vel": r_root_vel}


def total(c):
    return (W_TRACK * (c["r_pos"] + c["r_rot"]) + W_VEL * c["r_vel"] + W_ALIVE * c["r_alive"]
            + W_TILT * c["r_tilt"] + W_FOOT * c["r_foot"] - W_JERK * c["r_jerk"]
            + W_ROOT_POS * c.get("r_root_pos", 0.0) + W_ROOT_VEL * c.get("r_root_vel", 0.0))
