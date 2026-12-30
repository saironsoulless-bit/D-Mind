"""lipm_oracle.py — T4: аналитический LIPM-oracle (без обучения).

Идея: стопа ставится в capture point ξ = CoM + v_com/ω0 (+ k·(v−v_des)),
шаг по фазе (одна нога stance, другая swing), IK ноги на цель.

Проверка: МОЖЕТ ЛИ МОДЕЛЬ В ПРИНЦИПЕ ходить с capture-step (аналитический контроллер).
Если oracle не идёт — это предел модели/контактов, RL ни при чём.

Устройство:
  фаза: half-цикл T_step/2 на ногу; swing L -> swing R -> ...
  цель стопы в swing (Raibert): z_t = com_z + v_z*T_stance/2 + k*(v_z − v_des),
  приземление фиксированно в world; stance держит стопу на месте (world target).
  IK: leg_X (pitch) + knee_X (2-звенная сагиттальная), foot_X = −(leg_X+knee_X) (плоская стопа),
      leg_Z держит x (абдукция) = qw.
  прочие суставы = q_rest_work (спина/руки).

Запуск: python lipm_oracle.py [--T .8] [--vdes .3] [--k .1] [--hsw .08] [--iters 6] [--gif tag]
"""
import sys, os, json, math, argparse
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import numpy as np, torch, mujoco

import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
from track_env import RoxyTrackEnv
from ppo_vel import foot_contacts
from ppo_track2 import torso_up_y

BC = os.path.join(os.path.dirname(HERE), 'Data', 'bc')
CLIP = os.path.join(BC, 'stand_work_clip_15s.npz')
QW_PATH = os.path.join(BC, 'q_rest_work.npy')
G = 9.81
MASS = 96.74


def leg_names():
    return {'L': ('Left_leg_X', 'Left_Knee_X', 'Left_Foot_X', 'Left_leg_Z'),
            'R': ('Right_leg_X', 'Right_Knee_X', 'Right_Foot_X', 'Right_leg_Z')}


class LipmOracle:
    def __init__(self, env, T=0.8, vdes=0.3, k=0.10, hsw=0.08, iters=6, stance_T_frac=0.5,
                 kv_scale=1.0, freeze=True):
        self.env = env; self.m = env.m; self.d = env.d
        self.T = T; self.vdes = vdes; self.k = k; self.hsw = hsw; self.iters = iters
        self.stance_T_frac = stance_T_frac
        self.freeze = bool(freeze)   # True: цель приземления фиксируется на старте swing
        self.jn = leg_names()
        self.idx = {j['name']: i for i, j in enumerate(env.r.joints)}
        self.qw = np.load(QW_PATH).astype(np.float64)
        self.d2 = mujoco.MjData(self.m)
        self.side_bodies = {'L': 'Left_leg', 'R': 'Right_leg'}
        self.sole = {sd: [g for g in env._sole if (sd == 'L' and 'Left' in env.m.geom(g).name)
                          or (sd == 'R' and 'Right' in env.m.geom(g).name)] for sd in ('L', 'R')}
        # foot center = mean of sole geom xpos
        self.reset(0.0)

    # ---- helper FK/kinematics on scratch data ----
    def _q(self, sd, jn):
        return self.env.qadr[self.idx[self.jn[sd][jn]]]

    def _foot_center(self, d, sd):
        return np.mean(d.geom_xpos[self.sole[sd]], axis=0)

    def _hip_pos(self, d, sd):
        return d.xpos[self.m.body(self.side_bodies[sd]).id].copy()

    def reset(self, t0):
        env = self.env
        env._cache.clear(); env.set_clip(CLIP); env.reset(frame=0)
        self.t = 0
        self.phase = 0.0
        self.swing = None
        self.plant = {}
        for sd in ('L', 'R'):
            self.plant[sd] = self._foot_center(env.d, sd).copy()
        self.targets = {sd: self.plant[sd].copy() for sd in ('L', 'R')}
        self.liftoff = {}
        self.liftoff_seen = {'L': False, 'R': False}
        self.landed = {sd: True for sd in ('L', 'R')}
        self.ctrl = self.qw.copy()
        self.log = []
        self.n_alt = 0
        self.last_contact_side = None

    def com_v(self):
        d = self.d; m = self.m
        mujoco.mj_forward(m, d)
        jacp = np.zeros((3, m.nv))
        mujoco.mj_jacSubtreeCom(m, d, jacp, 1)
        com = d.subtree_com[1].copy()
        v = jacp @ d.qvel
        return com, v

    def _raibert_target(self, sd, com, v):
        """цель приземления: ξ + k·(v−v_des) (вперёд=+z; x — абдукция)."""
        w0 = math.sqrt(G / max(0.3, float(com[1])))
        tgt = np.array([com[0], 0.0, com[2]], float)
        # Raibert: x_foot = com + v*T_stance/2 + k*(v - v_des)
        Tst = self.T * self.stance_T_frac
        tgt[2] = com[2] + float(v[2]) * Tst / 2.0 + self.k * (float(v[2]) - self.vdes)
        tgt[0] = com[0] + float(v[0]) * Tst / 2.0
        tgt[1] = self.plant[sd][1]   # высота приземления = как сейчас
        return tgt

    def _ik_leg(self, sd, tgt, q_seed, iters=None):
        """IK: (leg_X, knee_X) → (z,y) foot center; foot_X = −(leg_X+knee_X).
        grid по (leg_X, knee_X) + локальное уточнение: глобально, без вырожденной ветви
        прямого колена (в стойке knee ≈ −0.017, якобиан там почти нулевой)."""
        m, d2 = self.m, self.d2
        env = self.env
        qx = self._q(sd, 0); qk = self._q(sd, 1); qf = self._q(sd, 2)
        d2.qpos[:] = env.d.qpos
        q0 = d2.qpos.copy()
        lo0, hi0 = env.lo[self.idx[self.jn[sd][0]]], env.hi[self.idx[self.jn[sd][0]]]
        lo1, hi1 = env.lo[self.idx[self.jn[sd][1]]], env.hi[self.idx[self.jn[sd][1]]]

        def fk(qs):
            d2.qpos[:] = q0
            d2.qpos[qx] = qs[0]; d2.qpos[qk] = qs[1]; d2.qpos[qf] = -(qs[0] + qs[1])
            mujoco.mj_forward(m, d2)
            return self._foot_center(d2, sd)

        # coarse grid: leg_X (гибкое сгибание) × knee (0..-1.8)
        gx = np.linspace(max(lo0, -1.2), min(hi0, 0.45), 9)
        gk = np.linspace(max(lo1, -1.6), 0.0, 11)
        best = None
        for ax in gx:
            for ak in gk:
                p = fk((ax, ak))
                e = (tgt[2] - p[2]) ** 2 + (tgt[1] - p[1]) ** 2
                if best is None or e < best[0]:
                    best = (e, np.array([ax, ak]))
        q = best[1]
        for it in range(iters or 8):
            p = fk(q)
            r = np.array([tgt[2] - p[2], tgt[1] - p[1]])
            if np.linalg.norm(r) < 2e-3: break
            J = np.zeros((2, 2)); eps = 2e-3
            for j in range(2):
                qs2 = q.copy(); qs2[j] += eps
                p2 = fk(qs2)
                J[:, j] = np.array([p2[2] - p[2], p2[1] - p[1]]) / eps
            try:
                dq = np.linalg.solve(J.T @ J + 5e-3 * np.eye(2), J.T @ r)
            except np.linalg.LinAlgError:
                break
            q = q + np.clip(dq, -0.25, 0.25)
            q[0] = np.clip(q[0], lo0, hi0); q[1] = np.clip(q[1], lo1, hi1)
        return q

    def step(self, t):
        env = self.env; d = env.d
        self.t = t
        com, v = self.com_v()
        # detect landing of the swing foot at the start of this call (state after previous step).
        # ВАЖНО: приземление считаем только ПОСЛЕ того, как стопа реально оторвалась (liftoff_seen).
        lc0, rc0 = foot_contacts(env)
        if self.swing is not None and not self.landed.get(self.swing, True):
            sd = self.swing
            in_contact = (lc0 and sd == 'L') or (rc0 and sd == 'R')
            if not in_contact:
                self.liftoff_seen[sd] = True
            elif self.liftoff_seen.get(sd, False):
                self.landed[sd] = True
                self.plant[sd] = self._foot_center(env.d, sd).copy()
                self.targets[sd] = self.plant[sd].copy()
        ph = (t / self.T) % 1.0
        # half cycle: [0,.5): L swing, [.5,1): R swing
        sw = 'L' if ph < 0.5 else 'R'
        st = 'R' if sw == 'L' else 'L'
        s = (ph if sw == 'L' else ph - 0.5) / 0.5  # 0..1 within swing window
        if self.swing != sw:
            # start new swing: compute target at liftoff (hold it fixed during the swing)
            self.swing = sw
            self.liftoff[sw] = self._foot_center(env.d, sw).copy()
            self.targets[sw] = self._raibert_target(sw, com, v)
            self.landed[sw] = False
            self.liftoff_seen[sw] = False
        # цель Raibert обновляем пока s < freeze_at (CoM ещё видим), затем фиксируем —
        # иначе цель «уезжает» и стопа ставится позади CoM.
        if not self.landed[sw] and s < getattr(self, 'freeze_at', 0.5):
            self.targets[sw] = self._raibert_target(sw, com, v)
        tgt_sw = self.targets[sw].copy()
        # vertical trajectory: lift then land
        lift = self.hsw * math.sin(math.pi * min(1.0, max(0.0, s)))
        tgt_sw[1] = self.plant[sw][1] + lift
        if s > 0.5 and self.landed[sw] is False:
            pass
        # horizontal: smooth from liftoff to target (first 60%), then hold (for landing)
        a = min(1.0, s / 0.6)
        a = a * a * (3 - 2 * a)
        tgt_sw[0] = self.liftoff[sw][0] * (1 - a) + self.targets[sw][0] * a
        tgt_sw[2] = self.liftoff[sw][2] * (1 - a) + self.targets[sw][2] * a
        tgt_st = self.targets[st].copy()

        ctrl = self.qw.copy()
        if not hasattr(self, 'ik_prev'):
            self.ik_prev = {}
        for sd, tgt in ((sw, tgt_sw), (st, tgt_st)):
            qs = [float(env.d.qpos[self._q(sd, 0)]), float(env.d.qpos[self._q(sd, 1)])]
            seedf = -(qs[0] + qs[1])
            qik = self._ik_leg(sd, tgt, np.array(qs))
            self.ik_prev[sd] = qik.copy()
            ctrl[self.idx[self.jn[sd][0]]] = qik[0]
            ctrl[self.idx[self.jn[sd][1]]] = qik[1]
            ctrl[self.idx[self.jn[sd][2]]] = -(qik[0] + qik[1])
        self.ctrl = ctrl
        return np.clip(ctrl, env.lo, env.hi), dict(phase=ph, swing=sw, s=s)


def run(env, oracle, seconds=8.0, record=False, record_gif=False):
    oracle.reset(0.0)
    n = 0; fr = []; vv = []; tl = []; hs = []; alt = 0; last = None; sl = []; prevg = None
    p0 = env.d.qpos[[0, 2]].copy()
    for k in range(int(seconds * 30)):
        ctrl, info = oracle.step(k / 30.0)
        env.step(ctrl); n += 1
        lc, rc = foot_contacts(env)
        sd = 'L' if (lc and not rc) else ('R' if (rc and not lc) else None)
        if sd is not None:
            if sd != last and last is not None: alt += 1
            last = sd
        _, quat, tilt, _ = env.model_state()
        tl.append(float(tilt)); vv.append(float(env.d.qvel[2])); hs.append(float(env.d.qpos[1]))
        if record:
            pos, q, _, _ = env.model_state()
            rp, rq, _, _ = env.ref_state(min(env.frame, env.T - 1))
            fr.append(dict(pos=np.asarray(pos).copy(), quat=np.asarray(q).copy(), root=env.d.qpos[0:3].copy(),
                           h=float(env.d.qpos[1]), ncon=int(env.policy_ncon()), v=float(env.d.qvel[2]),
                           tilt=float(tilt), alt=int(alt), mpjpe=float(np.linalg.norm(pos - rp, axis=1).mean()),
                           rpos=np.asarray(rp).copy(), rquat=np.asarray(rq).copy(), ncon_ref=int(env.ref_ncon(min(env.frame, env.T - 1)))))
        if env.d.qpos[1] < .6 or torso_up_y(quat) < .80:
            break
    surv = n / 30.0
    return dict(n=n, surv=round(surv, 2), vfwd=round(float(np.mean(vv)), 3),
                disp=round(float(np.linalg.norm(env.d.qpos[[0, 2]] - p0)), 2),
                alt=alt, tilt_max=round(float(np.max(tl)), 1), h_min=round(float(np.min(hs)), 3),
                h_end=round(float(env.d.qpos[1]), 3)), fr
