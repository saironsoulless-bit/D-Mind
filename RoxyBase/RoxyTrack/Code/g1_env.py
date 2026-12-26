"""g1_env.py — контрольный эксперимент: Unitree G1 (MuJoCo Menagerie) на нашей PPO-обвязке.

Цель: ответить «кто виноват: модель Roxy или наш пайплайн».
G1: 29 position-актуаторов (gain 500, forcerange 88–139 Нм → порог насыщения 0.1–0.28 рад, в 30× мягче Roxy),
33.3 кг, nq 36 / nv 35, keyframe stand (height .79).

Наша обвязка (та же, что ppo_vel.py):
    reward = 0.5·alive + 1.0·r_vel (target 0.5 м/с) + 0.3·r_up (tilt) + 0.3·r_gait (смена опоры)
    PPO: PPO-clip, σ=.2, авто-KL .08, 400k.

Action a ∈ R^29: ctrl = stand_angles + 0.25·a?  — нет: G1-контроллеры — position-актуаторы с ctrlrange в радианах.
Чтобы сохранить тот же контракт «a в единицах», используем ctrl = q_stand + α·a с α = 0.35 рад (мягкая зона:
порог насыщения G1 — 0.1–0.28 рад, т.е. α выше; действие управляет углом, а серво — момент ~500·Δ).
Альтернатива: a прямо = целевой угол; но для сопоставимости с нашим опытом — нормированное действие.
Берём ctrl = q_stand + α·a (α=0.35), σ=0.2 → σ·α = 0.07 рад → момент 500·0.07 = 35 Нм (в линейной зоне hip 88 Нм).
"""
import os, sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
MEN = os.path.join(os.path.dirname(HERE), 'Data', '_menagerie', 'menagerie')
G1_XML = os.path.join(MEN, 'unitree_g1', 'scene.xml')


class G1Env:
    """G1: obs 72 = q(29) + qd(29) + height(1) + quat(4) + lv(3) + av(3) + tilt(1) + [2 reserved]? → 70."""

    def __init__(self, seconds=10.0, ctrl_dt=1 / 30.0, alpha=0.35):
        import mujoco
        self.mj = mujoco
        self.m = mujoco.MjModel.from_xml_path(G1_XML)
        self.d = mujoco.MjData(self.m)
        self.nu = self.m.nu
        self.nq = self.m.nq; self.nv = self.m.nv
        self.alpha = alpha
        self.max_tau = np.abs(self.m.actuator_forcerange[:, 0]).astype(np.float64)
        self.kp = np.abs(self.m.actuator_gainprm[:, 0]).astype(np.float64)
        self.kv = np.abs(self.m.actuator_biasprm[:, 2]).astype(np.float64)
        self.dt_ctrl = ctrl_dt
        self.n_substeps = int(round(ctrl_dt / self.m.opt.timestep))
        self.dt = self.m.opt.timestep
        self.seconds = seconds
        self.max_steps = int(seconds / ctrl_dt)
        # keyframe stand
        mujoco.mj_resetDataKeyframe(self.m, self.d, 0)
        mujoco.mj_forward(self.m, self.d)
        self.q_stand = self.d.qpos[7:].copy()
        self.ctrl_stand = self.q_stand.copy()
        self.root_qadr = 0; self.j_qadr = np.arange(7, 7 + self.nu)
        self.j_dadr = np.arange(6, 6 + self.nu)
        # feet: bodies ankle_roll
        self.lfoot_body = self.m.body('left_ankle_roll_link').id
        self.rfoot_body = self.m.body('right_ankle_roll_link').id
        self._foot_geoms = self._collect_foot_geoms()
        self.obs_dim = 2 * self.nu + 1 + 4 + 3 + 3 + 1

    def _collect_foot_geoms(self):
        m = self.m
        lg = []; rg = []
        for i in range(m.ngeom):
            bid = m.geom_bodyid[i]
            if bid == self.lfoot_body: lg.append(i)
            if bid == self.rfoot_body: rg.append(i)
        return lg, rg

    def reset(self, noise=0.0):
        mj = self.mj
        mj.mj_resetDataKeyframe(self.m, self.d, 0)
        d = self.d
        if noise > 0:
            d.qpos[7:] += np.random.default_rng().normal(0, noise, self.nu)
            d.qpos[0] += np.random.default_rng().normal(0, 0.01)
            d.qpos[1] += np.random.default_rng().normal(0, 0.01)
        d.qvel[:] = 0.0
        mj.mj_forward(self.m, self.d)
        self.steps = 0
        self.last_single = None; self.n_alt = 0; self.lonly = 0; self.ronly = 0
        self.pos0 = d.qpos[0:2].copy()
        self.prev_rot = d.qpos[3:7].copy()
        return self.obs()

    def tilt_deg(self):
        R = self.d.xmat[self.m.body('torso_link').id].reshape(3, 3) if self.m.body('torso_link').id >= 0 else None
        up = np.array([0, 0, 1.0])
        yaw = self.yaw()
        fwd = np.array([np.cos(yaw), np.sin(yaw), 0.0])
        left = np.array([-np.sin(yaw), np.cos(yaw), 0.0])
        tilt = float(np.arccos(np.clip(R[:, 2] @ up, -1, 1)))
        return float(np.degrees(tilt)), float(np.degrees(np.arcsin(np.clip(R[:, 2] @ left, -1, 1))))

    def yaw(self):
        w, x, y, z = self.d.qpos[3:7]
        return float(np.arctan2(2 * (w * z + x * y), 1 - 2 * (y * y + z * z)))

    def foot_contacts(self):
        lg, rg = self._foot_geoms
        lc = rc = False
        for ci in range(self.d.ncon):
            c = self.d.contact[ci]
            g1, g2 = c.geom1, c.geom2
            if g1 in lg or g2 in lg: lc = True
            if g1 in rg or g2 in rg: rc = True
        return lc, rc

    def obs(self):
        d = self.d
        q = d.qpos[7:].copy(); qd = d.qvel[6:].copy()
        h = float(d.qpos[2]); quat = d.qpos[3:7].copy(); lv = d.qvel[0:3].copy(); av = d.qvel[3:6].copy()
        tilt, roll = self.tilt_deg()
        return np.concatenate([q, qd, [h], quat, lv, av, [tilt]]).astype(np.float32)

    def ctrl_from_action(self, a):
        return np.clip(self.q_stand + self.alpha * np.asarray(a, dtype=np.float64).reshape(-1),
                       self.m.actuator_ctrlrange[:, 0], self.m.actuator_ctrlrange[:, 1])

    def step(self, a):
        """a ∈ R^29 (в единицах α): ctrl = q_stand + α·a, затем n_substeps физических шагов."""
        self.d.ctrl[:] = self.ctrl_from_action(a)
        for _ in range(self.n_substeps):
            self.mj.mj_step(self.m, self.d)
        self.steps += 1
        return self.obs()

    def info(self):
        d = self.d
        tilt, roll = self.tilt_deg()
        yaw = self.yaw()
        vx, vy = float(d.qvel[0]), float(d.qvel[1])
        vfwd = vx * np.cos(yaw) + vy * np.sin(yaw)
        return dict(h=float(d.qpos[2]), tilt=tilt, roll=roll, yaw=yaw, vfwd=vfwd, vx=vx, vy=vy,
                    q=q_stand.copy() if False else d.qpos[7:].copy())
