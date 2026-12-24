"""track_env.py — RoxyTrack v3 tracking environment (MuJoCo).

Контракт (фиксируется):
  action (48): целевые углы PD-таргетов, клипятся в лимиты модели [lo,hi] (радианы).
  obs (206 при lookahead=1):
      [0:48]    qpos углов шарниров (rad)
      [48:96]   qvel углов (rad/s)
      [96]      root height (Hips y, m)
      [97:101]  root quat Hips (w,x,y,z)
      [101:104] root lin vel (world, m/s)
      [104:107] root ang vel (world, rad/s)
      [107:155] reference angles на кадре t (48)
      [155:203] reference angles на кадре t+lookahead (48)
      [203]     phase t/T (0..1)
      [204]     sin(2pi*t/T)
      [205]     cos(2pi*t/T)

Физика: dt=1/240 s, 8 подшагов на 30 Гц шаг (0.0333 s).
PD считается ВНУТРИ каждого физподшага на текущем состоянии:
      tau = kp*(a - q) - kd*qd,  ctrl = clip(tau, -maxforce, maxforce)
Старт эпизода: qpos = референс (root_pos/world_quat[0] + 48 углов), qvel=0.
"""
import json, os
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
from roxy_model import Roxy, NAMES  # noqa: E402

DATA = os.path.join(os.path.dirname(HERE), "Data", "dataset_v4")
MAN = os.path.join(DATA, "dataset_manifest.csv")


def bad_clip_ids():
    """Клипы с мусорными данными (|root_pos|>20 м, NaN) — исключаются из обучения."""
    pth = os.path.join(DATA, "bad_clips.txt")
    if not os.path.exists(pth):
        return set()
    out = set()
    for line in open(pth, encoding="utf-8"):
        if "::" in line:
            out.add(line.split("::")[0].strip())
    return out


class RoxyTrackEnv:
    def __init__(self, lookahead=1, wn=30.0, zeta=1.0, kp=None, kd=None, max_force_scale=1.0):
        import mujoco
        self.mj = mujoco
        self.r = Roxy()
        self.m = self.r.m; self.d = self.r.d
        self.qadr = self.r.qadr; self.dadr = self.r.dadr
        self.lo = self.r.lo.copy(); self.hi = self.r.hi.copy()
        self.nu = self.r.nu
        self.lookahead = lookahead
        self.dt_ctrl = 1.0 / 30.0
        self.n_substeps = 16
        self.dt = self.dt_ctrl / self.n_substeps
        self.m.opt.timestep = self.dt
        self.m.opt.gravity[:] = [0, -9.81, 0]
        # inertia-based PD gains
        d0 = mujoco.MjData(self.m)
        self.d.qpos[:] = self.m.qpos0
        mujoco.mj_forward(self.m, self.d)
        M = np.zeros((self.m.nv, self.m.nv)); mujoco.mj_fullM(self.m, self.d, M)
        self.inertia = np.diag(M)[self.dadr]
        self.kp = (self.inertia * wn * wn) if kp is None else kp
        self.kd = (2.0 * zeta * self.inertia * wn) if kd is None else kd
        self.maxforce = np.abs(self.m.actuator_ctrlrange[:, 1]).copy() * max_force_scale
        self.use_position_actuators = True
        self._sole = [g for g in range(self.m.ngeom) if self.m.geom(g).name.startswith('sole_')]
        # data refs
        self._cache = {}
        self.clip = None; self.Q = None; self.A = None; self.T = 0; self.frame = 0
        self.obs_dim = 96 + 11 + 48 * (1 + lookahead) + 3 + 13

    # ---------- data ----------
    def load_npz(self, path):
        if path in self._cache:
            d = self._cache[path]
        else:
            d = np.load(path, allow_pickle=True)
            Q, A = self.r.qpos_seq(d)
            qf = {k: np.asarray(d[k]) for k in ("root_pos", "world_quat", "world_pos", "local_quat")}
            d = {"Q": Q, "A": A, "T": len(Q), "root_pos": qf["root_pos"], "world_quat": qf["world_quat"],
                 "world_pos": qf["world_pos"], "local_quat": qf["local_quat"], "path": path}
            self._cache[path] = d
            if len(self._cache) > 8:
                self._cache.pop(next(iter(self._cache)))
        return d

    def set_clip(self, path):
        d = self.load_npz(path)
        self.clip = d; self.Q = d["Q"]; self.A = d["A"]; self.T = d["T"]
        self._refcache = {}
        self._ncon_cache = {}
        self._margin_cache = {}

    # ---------- env ----------
    def _min_sole_y(self):
        ys = []
        for g in self._sole:
            c = self.d.geom_xpos[g]; R = self.d.geom_xmat[g].reshape(3, 3)
            ys.append(c[1] - (abs(R[1, 2]) * self.m.geom_size[g, 1] + self.m.geom_size[g, 0]))
        return float(min(ys))

    def reset(self, path=None, frame=None):
        if path is not None:
            self.set_clip(path)
        if frame is None:
            frame = np.random.randint(0, max(1, self.T - self.lookahead - 1))
        self.frame = int(frame)
        self.mj.mj_resetData(self.m, self.d)
        self.d.qpos[:] = self.Q[self.frame]
        self.d.qvel[:] = 0.0
        _rp, _rv, _rq = self._ref_root(self.frame)
        self.d.qvel[0:6] = _rv
        self.d.ctrl[:] = 0.0
        self.mj.mj_forward(self.m, self.d)
        # per-frame grounding: сдвиг root по Y так, чтобы минимальная точка подошвы касалась пола (y=0)
        self.d.qpos[1] -= self._min_sole_y()
        self.mj.mj_forward(self.m, self.d)
        self.ep_steps = 0
        return self.obs()

    def obs(self):
        t = self.frame
        q = self.d.qpos[self.qadr].copy()
        qd = self.d.qvel[self.dadr].copy()
        hips = self.m.body("Hips").id
        height = float(self.d.qpos[1])
        quat = self.d.qpos[3:7].copy()            # wxyz
        lv = self.d.qvel[0:3].copy()
        av = self.d.qvel[3:6].copy()
        ta = min(t, self.T - 1)
        ref = self.A[ta]
        tl = min(t + self.lookahead, self.T - 1)
        refl = self.A[tl]
        ph = t / max(1, self.T - 1)
        rp1, rv1, rq1 = self._ref_root(tl)
        return np.concatenate([q, qd, [height], quat, lv, av, ref, refl,
                               [ph, np.sin(2 * np.pi * ph), np.cos(2 * np.pi * ph)],
                               rp1, rv1, rq1]).astype(np.float32)

    def _ref_root(self, t):
        """root эталона на кадре t: pos(3), vel lin(3)+ang(3), quat wxyz(4)."""
        t = int(min(max(t, 0), self.T - 1))
        Q = self.Q
        pos = Q[t][0:3].copy()
        qw = Q[t][3:7].copy()
        t2 = min(t + 1, self.T - 1); t1 = max(t - 1, 0)
        if t2 > t1:
            dt = (t2 - t1) / 30.0
            vel = np.zeros(6)
            vel[0:3] = np.clip((Q[t2][0:3] - Q[t1][0:3]) / dt, -10.0, 10.0)
            a = Q[t1][3:7]; b = Q[t2][3:7]
            cx, cy, cz, cw = -a[0], -a[1], -a[2], a[3]
            qx = b[3]*cx + b[0]*cw + b[1]*cz - b[2]*cy
            qy = b[3]*cy - b[0]*cz + b[1]*cw + b[2]*cx
            qz = b[3]*cz + b[0]*cy - b[1]*cx + b[2]*cw
            qww = b[3]*cw - b[0]*cx - b[1]*cy - b[2]*cz
            if qww < 0: qx, qy, qz, qww = -qx, -qy, -qz, -qww
            vn = (qx*qx + qy*qy + qz*qz) ** 0.5
            if vn > 1e-9:
                ang = 2 * np.arctan2(vn, qww)
                vel[3:6] = np.clip(np.array([qx, qy, qz]) / vn * (ang / dt), -20.0, 20.0)
        else:
            vel = np.zeros(6)
        return pos.astype(np.float32), vel.astype(np.float32), qw.astype(np.float32)

    def ensure_reflex(self, enabled=False, vest=True):
        if getattr(self, "_reflex", None) is None:
            from reflex_mj import Reflexes
            self._reflex = Reflexes(self)
        self._reflex.enabled = bool(enabled)
        self._reflex.vest_on = bool(vest)
        return self._reflex

    def step(self, action):
        # position-актуаторы MuJoCo: ctrl = целевой угол; сила kp*(ctrl-q)-kv*qd считается на КАЖДОМ
        # физическом подшаге внутри интегратора (implicit), поэтому здесь только задаём цель.
        a = np.clip(np.asarray(action, dtype=np.float64).reshape(-1), self.lo, self.hi)
        self.d.ctrl[:] = a
        for _ in range(self.n_substeps):
            if getattr(self, "_reflex", None) is not None and self._reflex.enabled:
                self._reflex.apply(self.d)
            self.mj.mj_step(self.m, self.d)
        self.frame += 1
        self.ep_steps += 1
        done = self.frame >= self.T - 1
        return self.obs(), 0.0, bool(done), {}

    def state_angles(self):
        return self.d.qpos[self.qadr].copy()




    # ---------- reference state (model-consistent, grounded) ----------
    def _ensure_ref(self):
        if getattr(self, "_dref", None) is None:
            self._dref = self.mj.MjData(self.m)
            self._bids = [self.m.body(n.replace(" ", "_")).id for n in NAMES]
            self._refcache = {}

    def ref_state(self, t):
        """(pos(21,3), quat(21,4) wxyz, tilt_deg, foot_y(2)) — эталон в модели, с grounding."""
        self._ensure_ref()
        t = int(min(max(t, 0), self.T - 1))
        if t in self._refcache:
            return self._refcache[t]
        dr = self._dref; m = self.m
        dr.qpos[:] = self.Q[t]; dr.qvel[:] = 0.0
        self.mj.mj_forward(m, dr)
        # grounding: сдвиг вниз до касания подошвой пола
        ys = []
        for g in self._sole:
            c = dr.geom_xpos[g]; R = dr.geom_xmat[g].reshape(3, 3)
            ys.append(c[1] - (abs(R[1, 2]) * m.geom_size[g, 1] + m.geom_size[g, 0]))
        dr.qpos[1] -= float(min(ys))
        self.mj.mj_forward(m, dr)
        pos = dr.xpos[self._bids].copy(); quat = dr.xquat[self._bids].copy()
        ch = pos[NAMES.index("Chest")] - pos[NAMES.index("Hips")]
        tilt = float(np.degrees(np.arccos(np.clip(ch[1] / max(np.linalg.norm(ch), 1e-9), -1, 1))))
        fy = np.array([pos[NAMES.index("Left Foot"), 1], pos[NAMES.index("Right Foot"), 1]])
        out = (pos, quat, tilt, fy)
        self._refcache[t] = out
        return out

    def _sole_heights(self, d):
        m = self.m; ys = []
        for g in self._sole:
            c = d.geom_xpos[g]; R = d.geom_xmat[g].reshape(3, 3)
            ys.append(c[1] - (abs(R[1, 2]) * m.geom_size[g, 1] + m.geom_size[g, 0]))
        return np.asarray(ys)

    def ref_ncon(self, t):
        """Сколько подошвенных капсул референса в контакте (y<0.005) на кадре t (кэш)."""
        self._ensure_ref()
        t = int(min(max(t, 0), self.T - 1))
        if not hasattr(self, "_ncon_cache"):
            self._ncon_cache = {}
        if t in self._ncon_cache:
            return self._ncon_cache[t]
        dr = self._dref; m = self.m
        dr.qpos[:] = self.Q[t]; dr.qvel[:] = 0.0
        self.mj.mj_forward(m, dr)
        ys = self._sole_heights(dr)
        dr.qpos[1] -= float(ys.min()); self.mj.mj_forward(m, dr)
        ys = self._sole_heights(dr)
        n = int((ys < 0.005).sum())
        self._ncon_cache[t] = n
        return n

    def policy_ncon(self):
        """Число подошвенных капсул в пределах 5 мм от пола (высотный прокси; согласован с ref_ncon)."""
        ys = self._sole_heights(self.d)
        return int((ys < 0.005).sum())

    def sole_min_height(self):
        return float(self._sole_heights(self.d).min())

    def ref_margin(self, t):
        """Горизонтальный запас CoM референса до границы опоры (м). <0 = CoM вне опоры."""
        self._ensure_ref()
        if not hasattr(self, "_margin_cache"):
            self._margin_cache = {}
        t = int(min(max(t, 0), self.T - 1))
        if t in self._margin_cache:
            return self._margin_cache[t]
        dr = self._dref; m = self.m
        dr.qpos[:] = self.Q[t]; dr.qvel[:] = 0.0
        self.mj.mj_forward(m, dr)
        ys = self._sole_heights(dr); dr.qpos[1] -= float(ys.min()); self.mj.mj_forward(m, dr)
        ys = self._sole_heights(dr); pts = []
        for i, g in enumerate(self._sole):
            if ys[i] < 0.01:
                c = dr.geom_xpos[g]; pts.append((c[0], c[2]))
        if not pts:
            val = -0.5
        else:
            pts = np.asarray(pts); com = dr.subtree_com[1]
            dx = min(com[0] - pts[:, 0].min(), pts[:, 0].max() - com[0])
            dz = min(com[2] - pts[:, 1].min(), pts[:, 1].max() - com[2])
            val = float(min(dx, dz))
        self._margin_cache[t] = val
        return val

    def model_state(self):
        self._ensure_ref()
        pos = self.d.xpos[self._bids].copy(); quat = self.d.xquat[self._bids].copy()
        ch = pos[NAMES.index("Chest")] - pos[NAMES.index("Hips")]
        tilt = float(np.degrees(np.arccos(np.clip(ch[1] / max(np.linalg.norm(ch), 1e-9), -1, 1))))
        fy = np.array([pos[NAMES.index("Left Foot"), 1], pos[NAMES.index("Right Foot"), 1]])
        return pos, quat, tilt, fy


if __name__ == "__main__":
    # простой тест: удержать референсную позу с PD (action = ref angles)
    import sys, time
    env = RoxyTrackEnv()
    man = list(__import__("csv").DictReader(open(MAN, encoding="utf-8-sig")))
    for ds in ("LAFAN1", "CMU_MoCap", "BandaiNamco", "SomaUniform", "100STYLE"):
        row = [m for m in man if m["dataset"] == ds][0]
        env.set_clip(row["npz"])
        env.reset(frame=0)
        q0 = env.d.qpos.copy()
        t0 = time.time(); n = 90
        maxdev = 0.0; heights = []
        for k in range(n):
            f = min(env.frame, env.T - 1)
            obs, r, done, info = env.step(env.A[f])
            heights.append(float(env.d.qpos[1]))
            maxdev = max(maxdev, float(np.max(np.abs(env.d.qpos[env.qadr] - env.A[min(env.frame, env.T - 1)]))))
            if done: break
        print("%-12s T=%5d steps=%d  h0=%.3f hmin=%.3f hmax=%.3f  max|dth|=%.3f rad  nan=%s  t=%.2fs" % (
            ds, env.T, k + 1, q0[1], min(heights), max(heights), maxdev, not np.isfinite(obs).all(), time.time() - t0))
