"""reward_dm.py — DeepMimic-style структура reward + curriculum регуляризации.

Термины (веса как в DeepMimic: 0.65 / 0.10 / 0.15 / 0.10):
  pose      w_p=0.65 : 0.5*(exp(-MPJPE²/(2σp²)) + exp(-e_rot²/(2σr²)))   [MPJPE+ориентации 21 кости]
  velocity  w_v=0.10 : exp(-|Δv_root|²/(2σv²)) * exp(-|Δω_root|²/(2σw²)) * exp(-|Δq̇|²/(2σqd²))
  ee        w_e=0.15 : exp(-mean_ee |Δp|²/(2σe²))  по 6 end-effector (L/R Foot, Toe, Hand)
  com       w_c=0.10 : exp(-|ΔCoM|²/(2σc²))
  alive     w_a=0.02 (условный, MPJPE<0.5) — сверху
Регуляризация (curriculum): tilt/foot/jerk с множителем λ_reg, растущим 0→1 за warmup шагов.
Все shaping-термы гейчатся gate=exp(-MPJPE²/(2·0.25²)).
"""
import numpy as np

W_POSE = 0.65
W_VEL = 0.10
W_EE = 0.15
W_COM = 0.10
W_CP = 0.08      # capture point / баланс (0.05-0.10)
W_CONTACT = 0.25  # соответствие числа контактов эталону (анти-«полёт»)
SIGMA_NCON = 0.5
W_FLIGHT = 0.20   # штраф за полёт: недостающие контакты относительно эталона
W_ALIVE = 0.08
W_TILT = 0.12
W_FOOT = 0.05
W_JERK = 0.01

SIGMA_POS = 0.20
SIGMA_ROT = 0.30
SIGMA_V = 0.50
SIGMA_W = 1.0
SIGMA_QD = 2.0
SIGMA_EE = 0.15
SIGMA_COM = 0.15
SIGMA_CP = 0.20
SIGMA_GATE = 0.25
ALIVE_MPJPE = 0.50
TILT_MAX = 60.0
FOOT_SIGMA = 0.05

EE_IDX = {"Left Foot": 15, "Right Foot": 19, "Left Toe": 16, "Right Toe": 20, "Left Hand": 8, "Right Hand": 12}
EE_NAMES_DEFAULT = ["Left Toe", "Right Toe", "Left Foot", "Right Foot", "Left Hand", "Right Hand"]


def quat_angle(a, b):
    d = np.abs(np.sum(np.asarray(a) * np.asarray(b), axis=-1))
    return 2.0 * np.arccos(np.clip(d, -1.0, 1.0))


def mpjpe(pos, ref):
    return float(np.linalg.norm(np.asarray(pos) - np.asarray(ref), axis=-1).mean())


def components(pos, ref_pos, quat, ref_quat, tilt_deg, foot_clear_err, action, prev_action,
               root_vel=None, ref_root_vel=None, alive=True, root_pos=None, ref_root_pos=None,
               ee_err=None, com_err=None, joint_vel_err=None, lam_reg=1.0, cp_err=None, ncon_err=None,
               ncon_pol=None, ncon_ref=None):
    e_pos = mpjpe(pos, ref_pos)
    e_rot = float(quat_angle(quat, ref_quat).mean())
    r_pos = float(np.exp(-(e_pos ** 2) / (2 * SIGMA_POS ** 2)))
    r_rot = float(np.exp(-(e_rot ** 2) / (2 * SIGMA_ROT ** 2)))
    gate = float(np.exp(-(e_pos ** 2) / (2 * SIGMA_GATE ** 2)))
    r_pose = 0.5 * (r_pos + r_rot * gate)
    if root_vel is not None and ref_root_vel is not None:
        dv = np.asarray(root_vel[:3], float) - np.asarray(ref_root_vel[:3], float)
        dw = np.asarray(root_vel[3:6], float) - np.asarray(ref_root_vel[3:6], float)
        r_v = float(np.exp(-float(dv @ dv) / (2 * SIGMA_V ** 2)) * np.exp(-float(dw @ dw) / (2 * SIGMA_W ** 2)))
        if joint_vel_err is not None:
            r_v *= float(np.exp(-float(np.mean(np.asarray(joint_vel_err, float) ** 2)) / (2 * SIGMA_QD ** 2)))
    else:
        r_v = 0.0
    if ee_err is not None:
        r_ee = float(np.exp(-float(np.mean(np.asarray(ee_err, float) ** 2)) / (2 * SIGMA_EE ** 2)))
    else:
        r_ee = 0.0
    if com_err is not None:
        r_com = float(np.exp(-float(np.asarray(com_err, float) @ np.asarray(com_err, float)) / (2 * SIGMA_COM ** 2)))
    else:
        r_com = 0.0
    if root_pos is not None and ref_root_pos is not None:
        _dp = np.asarray(root_pos, float) - np.asarray(ref_root_pos, float)
        r_root_pos = float(np.exp(-(_dp @ _dp) / (2 * 0.10 ** 2)))
    else:
        r_root_pos = 0.0
    r_root_vel = float(np.exp(-(dv @ dv) / (2 * 0.50 ** 2))) if (root_vel is not None and ref_root_vel is not None) else 0.0
    if cp_err is not None:
        r_cp = float(np.exp(-float(np.asarray(cp_err, float) @ np.asarray(cp_err, float)) / (2 * SIGMA_CP ** 2)))
    else:
        r_cp = 0.0
    if ncon_err is not None:
        r_contact = float(np.exp(-float(ncon_err) ** 2 / (2 * SIGMA_NCON ** 2)))
    else:
        r_contact = 0.0
    if ncon_pol is not None and ncon_ref is not None and ncon_ref > 0:
        flight_pen = max(0.0, float(ncon_ref) - float(ncon_pol)) / max(float(ncon_ref), 1.0)
    else:
        flight_pen = 0.0
    r_alive = 1.0 if (alive and e_pos < ALIVE_MPJPE) else 0.0
    r_tilt = float(max(0.0, 1.0 - abs(tilt_deg) / TILT_MAX)) * gate
    r_foot = float(np.exp(-(np.asarray(foot_clear_err, float) ** 2).mean() / (2 * FOOT_SIGMA ** 2))) * gate
    r_jerk = float(np.mean((np.asarray(action, float) - np.asarray(prev_action, float)) ** 2))
    return {"e_pos": e_pos, "e_rot": e_rot, "r_pose": r_pose, "r_pos": r_pos, "r_rot": r_rot, "gate": gate,
            "r_v": r_v, "r_ee": r_ee, "r_com": r_com, "r_alive": r_alive, "r_tilt": r_tilt, "r_foot": r_foot,
            "r_jerk": r_jerk, "lam_reg": float(lam_reg),
            "r_root_pos": r_root_pos, "r_root_vel": r_root_vel, "r_cp": r_cp, "r_contact": r_contact,
            "flight_pen": flight_pen}


def total(c, w_pose=None, w_contact=None, w_flight=None):
    """Веса можно переопределить (куррикулум contact-приоритета)."""
    wp = W_POSE if w_pose is None else w_pose
    wc = W_CONTACT if w_contact is None else w_contact
    wf = W_FLIGHT if w_flight is None else w_flight
    reg = float(c.get("lam_reg", 1.0)) * (W_TILT * c["r_tilt"] + W_FOOT * c["r_foot"] - W_JERK * c["r_jerk"])
    track = (wp * c["r_pose"] + W_VEL * c["r_v"] + W_EE * c["r_ee"] + W_COM * c["r_com"]
             + 0.15 * c.get("r_root_pos", 0.0) + 0.15 * c.get("r_root_vel", 0.0)
             + W_CP * c.get("r_cp", 0.0) + wc * c.get("r_contact", 0.0)
             - wf * c.get("flight_pen", 0.0))
    return track + W_ALIVE * c["r_alive"] + reg
