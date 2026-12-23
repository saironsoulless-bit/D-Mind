"""reward_track.py — motion-tracking reward для PPO (стандарт DeepMimic/VMP).

r = w_track * (r_pos + r_rot) + w_alive * r_alive + w_tilt * r_tilt + w_foot * r_foot - w_jerk * r_jerk
  r_pos   = exp(-MPJPE^2 / (2*sigma_pos^2))      (MPJPE по 21 телу, м)
  r_rot   = exp(-e_rot^2 / (2*sigma_rot^2))      (средний угол между ориентациями, рад)
  r_alive = 1 (пока не упал)
  r_tilt  = max(0, 1 - tilt_deg/60)
  r_foot  = exp(-(clearance_err)^2/(2*0.05^2)) для стоп в фазе полёта (упрощённо: 1 - |err|/0.1, clip 0..1)
  r_jerk  = mean((a_t - a_{t-1})^2)
Веса по умолчанию: 0.6/0.15/0.05/0.05/0.02 — tracking доминирует, но политика может отклоняться.
"""
import numpy as np

W_TRACK = 0.6
W_ALIVE = 0.15
W_TILT = 0.05
W_FOOT = 0.05
W_JERK = 0.02
SIGMA_POS = 0.10      # м
SIGMA_ROT = 0.30      # рад (~17°)
TILT_MAX = 60.0
FOOT_SIGMA = 0.05


def quat_angle(a, b):
    """угол между кватернионами (wxyz), массив (N,4) -> (N,)"""
    a = np.asarray(a, float); b = np.asarray(b, float)
    d = np.abs(np.sum(a * b, axis=-1))
    return 2.0 * np.arccos(np.clip(d, -1.0, 1.0))


def mpjpe(pos, ref):
    return float(np.linalg.norm(np.asarray(pos) - np.asarray(ref), axis=-1).mean())


def components(pos, ref_pos, quat, ref_quat, tilt_deg, foot_clear_err, action, prev_action,
               alive=True):
    e_pos = mpjpe(pos, ref_pos)
    e_rot = float(quat_angle(quat, ref_quat).mean())
    r_pos = float(np.exp(-(e_pos ** 2) / (2 * SIGMA_POS ** 2)))
    r_rot = float(np.exp(-(e_rot ** 2) / (2 * SIGMA_ROT ** 2)))
    r_alive = 1.0 if alive else 0.0
    r_tilt = float(max(0.0, 1.0 - abs(tilt_deg) / TILT_MAX))
    r_foot = float(np.exp(-(np.asarray(foot_clear_err, float) ** 2).mean() / (2 * FOOT_SIGMA ** 2)))
    r_jerk = float(np.mean((np.asarray(action, float) - np.asarray(prev_action, float)) ** 2))
    return {"e_pos": e_pos, "e_rot": e_rot, "r_pos": r_pos, "r_rot": r_rot, "r_alive": r_alive,
            "r_tilt": r_tilt, "r_foot": r_foot, "r_jerk": r_jerk}


def total(c):
    return (W_TRACK * (c["r_pos"] + c["r_rot"]) + W_ALIVE * c["r_alive"] + W_TILT * c["r_tilt"]
            + W_FOOT * c["r_foot"] - W_JERK * c["r_jerk"])
