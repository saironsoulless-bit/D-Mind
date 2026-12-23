"""reflex_mj.py — фиксированные рефлекторные слои в MuJoCo (не обучаются).

1) Stretch reflex: на каждом физическом подшаге для каждого из 48 суставов
   tau = -(k_ref*spring_g*err + d_ref*damper_g*qdot),  k_ref=0.08, d_ref=0.02,
   err — отклонение от rest-позы по оси шарнира, qdot — скорость по DOF.
   Прикладывается как qfrc_applied (в дополнение к position-актуаторам).
2) Вестибулоспинальный рефлекс v2 (порт из Unity RoxyStanceAgent):
   tau_vest = reflexVest * (m*g*h) * tilt_rad, ось = cross(torso_up, world_up),
   прикладывается к ногам/стопам (поровну на 4 тела), reflexVest=0.3.

Коэффициенты групп (Unity RoxyMuscles.SpringFor/DamperFor):
  toe 1700/75, ankle 7100/285, knee 12750/510, hip 21375/855,
  torso 2000/80, neck 850/34, shoulder 3000/125, elbow 80/80, hand 56/56, finger 300/15
"""
import numpy as np

SPRING = {"toe": 1700.0, "ankle": 7100.0, "knee": 12750.0, "hip": 21375.0, "torso": 2000.0,
          "neck": 850.0, "shoulder": 3000.0, "elbow": 80.0, "hand": 56.0, "finger": 300.0}
DAMPER = {"toe": 75.0, "ankle": 285.0, "knee": 510.0, "hip": 855.0, "torso": 80.0,
          "neck": 34.0, "shoulder": 125.0, "elbow": 80.0, "hand": 56.0, "finger": 15.0}

# группа для каждого сустава MuJoCo (по префиксу имени)
GROUP_OF_PREFIX = {
    "Spine": "torso", "Chest": "torso", "Neck": "neck", "Head": "neck",
    "Left Shoulder": "shoulder", "Right Shoulder": "shoulder",
    "Left Arm": "shoulder", "Right Arm": "shoulder",
    "Left Elbow": "elbow", "Right Elbow": "elbow",
    "Left Hand": "hand", "Right Hand": "hand",
    "Left leg": "hip", "Right leg": "hip",
    "Left Knee": "knee", "Right Knee": "knee",
    "Left Foot": "ankle", "Right Foot": "ankle",
    "Left Toe": "toe", "Right Toe": "toe",
}
VEST_BODIES = ("Left leg", "Right leg", "Left Foot", "Right Foot")


class Reflexes:
    def __init__(self, env, k_ref=0.08, d_ref=0.02, vest=0.3, mass=96.74, h_com=0.84):
        self.env = env
        m = env.m
        self.nu = m.nu
        self.jname = []
        self.spring = np.zeros(self.nu)
        self.damper = np.zeros(self.nu)
        self.jid = []
        self.rest = np.zeros(self.nu)
        for a in range(m.nu):
            jid = int(m.actuator_trnid[a, 0])
            jn = m.joint(jid).name
            self.jname.append(jn)
            self.jid.append(jid)
            self.rest[a] = float(m.qpos0[m.jnt_qposadr[jid]])
            g = None
            for pref, grp in GROUP_OF_PREFIX.items():
                if jn.startswith(pref + "_"):
                    g = grp; break
            if g is None:
                g = "torso"
            self.spring[a] = SPRING[g] * k_ref
            self.damper[a] = DAMPER[g] * d_ref
        self.qadr = np.array([m.jnt_qposadr[j] for j in self.jid])
        self.dadr = np.array([m.jnt_dofadr[j] for j in self.jid])
        self.vest_bodies = [int(m.body(b.replace(" ", "_")).id) for b in VEST_BODIES if int(m.body(b.replace(" ", "_")).id) >= 0]
        self.vest_k = vest * mass * 9.81 * h_com
        self.enabled = True
        self.vest_on = True
        self._qf = np.zeros(m.nv)

    def _torso_up(self, d):
        # up-вектор торса (Chest) в мировых координатах
        m = self.env.m
        bid = m.body("Chest").id
        R = d.xmat[bid].reshape(3, 3)
        return R[:, 1].copy()

    def apply(self, d, trem=0.002):
        """Вызывается на КАЖДОМ физическом подшаге, до mj_step."""
        if not self.enabled:
            d.qfrc_applied[:] = 0.0
            return
        m = self.env.m
        d.qfrc_applied[:] = 0.0
        if m.nv == 0:
            return
        q = d.qpos[self.qadr]
        qd = d.qvel[self.dadr]
        err = q - self.rest
        # нормализация угла в (-pi, pi]
        err = (err + np.pi) % (2 * np.pi) - np.pi
        tau = -(self.spring * err + self.damper * qd)
        d.qfrc_applied[self.dadr] += tau
        # ---- вестибулярка: момент возврата вокруг поперечной оси
        if self.vest_on and self.vest_bodies:
            up = self._torso_up(d)
            tilt = float(np.arccos(np.clip(up[1], -1.0, 1.0)))
            if tilt > 1e-4:
                axis = np.cross(up, np.array([0.0, 1.0, 0.0]))
                n = np.linalg.norm(axis)
                if n > 1e-9:
                    axis = axis / n
                    tau_total = self.vest_k * tilt / len(self.vest_bodies)
                    # проекция оси на оси шарниров этих тел
                    jt = np.ravel(m.jnt_type); ja = m.jnt_axis; jd = np.ravel(m.jnt_dofadr)
                    for b in self.vest_bodies:
                        bj = m.body(b)
                        jn0 = int(np.ravel(bj.jntadr)[0]); jn1 = int(np.ravel(bj.jntnum)[0])
                        R = d.xmat[b].reshape(3, 3)
                        for j in range(jn0, jn0 + jn1):
                            if int(jt[j]) != 3:   # hinge
                                continue
                            ax_w = R @ ja[j]
                            d.qfrc_applied[int(jd[j])] += float(ax_w @ axis) * tau_total
