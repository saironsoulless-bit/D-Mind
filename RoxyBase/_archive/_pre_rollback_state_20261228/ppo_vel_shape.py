"""ppo_vel_shape.py — приказ (6) задача 1+3: gait shaping + pure-velocity PPO на g1gain_sole XML.

Reward (shaping):
    r_vel       = clip(1 − |vfwd − 0.5|/0.5, 0, 1)                 вес 1.0
    r_up        = clip(1 − tilt/60°, 0, 1)                          вес 0.6
    r_alive     = 1[h≥0.6]                                          вес 0.5
    r_gait      = 1 если single-support (L-only или R-only), иначе 0 — НЕПРЕРЫВНЫЙ   вес 0.4
    r_foot_lift = exp(−((foot_h − 0.07)/0.04)²), foot_h = max(height L, height R)    вес 0.6
    r_ds        = −(ncon_both/6) если vfwd > 0.1 и обе стопы в контакте            вес 0.4
    tilt-терминация: term если tilt > 25° (плюс штраф −2·max(0, tilt−20°))
Эпизод: stand_work_clip (5 с), старт со стойки — как G1.
Init gate_policy (obs 219), σ=.04, lr 5e-5, KL .08, 400k.
"""
import argparse, json, os, sys, time
import numpy as np
import torch
import torch.nn as nn

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import g1gain_env
g1gain_env.use_g1gain_sole()
from track_env import RoxyTrackEnv  # noqa: E402
from bc_train_fast import Policy  # noqa: E402
from ppo_track2 import Critic  # noqa: E402
from ppo_vel import foot_contacts, yaw_of, OBS_DIM  # noqa: E402
from world_com import support_margin  # noqa: E402

ROOT = os.path.dirname(HERE); BC = os.path.join(ROOT, 'Data', 'bc')
ET_H = 0.6
TILT_TERM = 25.0
TILT_PEN = 20.0
TILT_PEN_W = 2.0
W_ALIVE, W_VEL, W_UP, W_GAIT, W_LIFT, W_DS = 0.5, 1.0, 0.6, 0.4, 0.6, 0.4
W_COM = 0.0
W_HEAD = 0.0          # вес удержания курса: 0.5*(1+cos(yaw−yaw0))
VEL_PROG = False      # True: r_vel = clip(1−|vproj(yaw0)−target|/target) вместо vfwd (текущий yaw)
W_PROG = 0.0          # вес r_root_progress (potential: прирост root_disp вдоль yaw0)
W_LOCK = 0.0          # вес r_heading yaw-lock: exp(−(dyaw/0.3)²)
W_YAW_RATE = 0.0      # вес штрафа yaw-rate (rad/s)
W_STALL = 0.0         # вес штрафа за топтание: vprog<0.1 после 2 c
HARD_PHASE = False    # жёсткая фаза (приказ 12 п.3): не тот контакт в фазе → terminate
HARD_STATUE = False   # terminate если root_disp за 2 c < 0.3 м («статуя»)
PHASE_TOL = 0.0       # окно допуска у границы фазы (±доля фазы), где допустим both (переход опоры)
W_SLIDE = 0.0         # вес штрафа за скольжение стопы в контакте (приказ 13): −w·max(0, |v_foot_xz|−0.2)
SLIDE_VTH = 0.2       # порог скорости (м/с), ниже — не штрафуется
ALT_MIN_FRAMES = 5    # фильтр flicker: single-support сегмент короче — не считается сменой опоры
SLIDE_TERM = None     # hard foot-lock: terminate если slide_v > SLIDE_TERM в контакте
# === RECOVERY (приказ 14): мягкая терминация + толчки + potential r_recover ===
SOFT_TERM = False     # True: term если (tilt>=35 и cmargin<-0.15) или h<0.6 (даём время выправиться 25-35°)
PUSH_ON = False       # True: случайные толчки 5-15 Н·с на торс, каждые 1-2 с, с первого шага
PUSH_LO, PUSH_HI = 5.0, 15.0
W_REC = 0.0           # potential-based: w·(tilt_prev−tilt_curr)/60 (градусы), награда за уменьшение наклона
MASS_C = 96.74
SOFT_TILT = 35.0
SOFT_MARG = -0.15
LEG_ONLY = False   # Диагностика 1 (приказ 16): заморозить все актуаторы кроме hip/knee/ankle (14)
COM_TARGET, COM_SIGMA = 0.02, 0.03
TERM_MARGIN = None   # hard terminate если cmargin < TERM_MARGIN (напр. -0.1)
GAIT_MODE = 'single'   # 'single' (старый r_gait) | 'phase' (расписание по фазе T)
PHASE_T = 1.0          # с, период расписания
W_SCHED = 0.0          # вес r_gait_schedule в phase-режиме
SCHED_MISMATCH = -0.5  # r при несовпадении контакта с фазой
COM_MODE = 'exp'   # 'exp' | 'linear' (linear: clip(margin/COM_SCALE,0,1) — ненулевой градиент при margin<0)
COM_SCALE = 0.0925
EP_CAP = 150
V_TARGET = 0.5
LIFT_TARGET, LIFT_SIGMA = 0.07, 0.04
SHUF_LIFT, SHUF_V, W_SHUF = 0.015, 0.05, 0.0
DS_VTHRESH = 0.1
LEG_MASK = None  # заполняется в main (bootstrap) по именам актуаторов


class ShapedRoll:
    def __init__(self, env, rows, rng):
        self.env = env; self.rows = rows; self.rng = rng

    def reset(self, rows=None):
        env = self.env; rng = self.rng
        pool = self.rows if rows is None else rows
        r = pool[int(rng.integers(0, len(pool)))]
        env._cache.clear(); env.set_clip(r['npz']); T = env.T
        env.reset(frame=int(rng.integers(0, max(1, T - 2))) if rows is None else 0)
        self.steps = 0; self.last_single = None; self.n_alt = 0; self.lonly = 0; self.ronly = 0
        self.obs = env.obs().astype(np.float32)
        self.pos0 = env.d.qpos[[0, 2]].copy()
        self.yaw0 = yaw_of(env.d.qpos[3:7])
        self.prev_disp = 0.0
        self.prev_gpos = None
        self.seg_label = None; self.seg_len = 0; self.n_alt_filt = 0; self.last_seg_done = None
        self.prev_tilt = float(env.model_state()[2])
        self.cur_push = None; self.push_log = []
        self.locked_ctrl = None
        self.push_at = (float(rng.uniform(0.8, 1.4)) * 30.0) if PUSH_ON else None
        return self.obs

    def _foot_heights(self):
        env = self.env
        ys = env._sole_heights(env.d)
        names = env.m.geom
        l = [ys[i] for i, g in enumerate(env._sole) if 'Left' in names(g).name]
        r = [ys[i] for i, g in enumerate(env._sole) if 'Right' in names(g).name]
        return float(np.min(l)), float(np.min(r))

    def _compute_lock(self):
        """Значения ctrl для не-ножных актуаторов = поза стойки (из текущего qpos)."""
        m = self.env.m
        q = self.env.d.qpos
        c = np.zeros(m.nu, np.float64)
        for i in range(m.nu):
            j = int(m.actuator_trnid[i, 0])
            c[i] = q[m.jnt_qposadr[j]]
        return c

    def step(self, a):
        env = self.env
        if LEG_ONLY:
            if self.locked_ctrl is None:
                self.locked_ctrl = self._compute_lock()
            a = np.where(LEG_MASK, a, self.locked_ctrl)
        if PUSH_ON and self.push_at is not None and self.steps >= self.push_at:
            J = float(self.rng.uniform(PUSH_LO, PUSH_HI)); az = float(self.rng.uniform(0.0, 2.0 * np.pi))
            env.d.qvel[0] += J * np.cos(az) / MASS_C; env.d.qvel[2] += J * np.sin(az) / MASS_C
            self.cur_push = dict(t=round(self.steps / 30.0, 2), amp=round(J, 2), az=round(float(np.degrees(az)), 0),
                                 tilt_before=round(self.prev_tilt, 1), peak=round(self.prev_tilt, 1), t0=self.steps)
            self.push_at = self.steps + float(self.rng.uniform(1.0, 2.0)) * 30.0
        env.step(np.clip(a, env.lo, env.hi)); self.steps += 1
        h = float(env.d.qpos[1])
        _, quat, tilt, _ = env.model_state()
        yaw = yaw_of(env.d.qpos[3:7])
        vx, vz = float(env.d.qvel[0]), float(env.d.qvel[2])
        vfwd = vx * np.sin(yaw) + vz * np.cos(yaw)
        hl, hr = self._foot_heights()
        foot_h = max(hl, hr)                        # clearance = max по стопам (оторвалась хоть одна)
        alive = 1.0 if (h >= ET_H and (tilt < TILT_TERM or SOFT_TERM)) else 0.0
        r_recover = W_REC * max(0.0, self.prev_tilt - float(tilt)) / 60.0 if W_REC != 0.0 else 0.0
        vprog = vx * float(np.sin(self.yaw0)) + vz * float(np.cos(self.yaw0))   # проекция на НАЧАЛЬНЫЙ курс
        r_vel = float(np.clip(1.0 - abs((vprog if VEL_PROG else vfwd) - V_TARGET) / V_TARGET, 0.0, 1.0))
        r_up = float(np.clip(1.0 - tilt / 60.0, 0.0, 1.0))
        dyaw = float(np.arctan2(np.sin(yaw - self.yaw0), np.cos(yaw - self.yaw0)))
        r_heading = 0.5 * (1.0 + float(np.cos(dyaw)))   # 1 при исходном курсе, 0 при развороте на 180°
        # --- root progress вдоль начального курса + yaw-lock + yaw-rate + штраф за топтание (приказ 12)
        _p = env.d.qpos[[0, 2]]
        disp = float(np.linalg.norm(_p - self.pos0))
        r_root_prog = float(np.clip((disp - self.prev_disp) / (0.5 * env.dt_ctrl), -1.0, 1.0))   # potential: прирост disp
        self.prev_disp = disp
        r_lock = float(np.exp(-(dyaw / 0.3) ** 2))
        yaw_rate = float(env.d.qvel[4])            # угловая скорость вокруг up=y
        r_yaw_rate = -yaw_rate * yaw_rate
        r_stall = -(1.0 if (self.steps > 60 and vprog < 0.1) else 0.0)
        lc, rc = foot_contacts(env)
        single = 'L' if (lc and not rc) else ('R' if (rc and not lc) else None)
        if lc and not rc: self.lonly += 1
        if rc and not lc: self.ronly += 1
        new_alt = False
        if single is not None:
            if self.last_single is not None and single != self.last_single:
                new_alt = True; self.n_alt += 1
            self.last_single = single
        # === SLIDE (приказ 13): скорость sole-геом в xz для стопы В КОНТАКТЕ ===
        gpos = env.d.geom_xpos.copy()
        fsL = fsR = 0.0
        if self.prev_gpos is not None:
            for gi in env._sole:
                nm = env.m.geom(gi).name
                dv = np.hypot(gpos[gi][0] - self.prev_gpos[gi][0], gpos[gi][2] - self.prev_gpos[gi][2]) / env.dt_ctrl
                if 'Left' in nm: fsL = max(fsL, dv)
                else: fsR = max(fsR, dv)
        self.prev_gpos = gpos
        slide_v = max(fsL if lc else 0.0, fsR if rc else 0.0)   # скорость стопы, которая в контакте
        r_slide = -(max(0.0, slide_v - SLIDE_VTH))
        # === ALT filtered: считаем смену опоры только если single-support держится > ALT_MIN_FRAMES кадров ===
        if single is not None:
            if single == self.seg_label: self.seg_len += 1
            else:
                if self.seg_label is not None and self.seg_len > ALT_MIN_FRAMES:
                    if self.last_seg_done is not None and self.last_seg_done != self.seg_label: self.n_alt_filt += 1
                    self.last_seg_done = self.seg_label
                self.seg_label = single; self.seg_len = 1
        else:
            if self.seg_label is not None and self.seg_len > ALT_MIN_FRAMES:
                if self.last_seg_done is not None and self.last_seg_done != self.seg_label: self.n_alt_filt += 1
                self.last_seg_done = self.seg_label
            self.seg_label = None; self.seg_len = 0
        _p0 = env.d.qpos[[0, 2]]
        disp_pre = float(np.linalg.norm(_p0 - self.pos0))
        # === phase-based gait schedule (приказ 10): T=1 c, первая половина — опора L (R поднята), вторая — опора R ===
        ph = (self.steps / 30.0) % PHASE_T / PHASE_T
        phase_L = ph < 0.5
        match = (single == ('L' if phase_L else 'R'))
        r_gait_sched = 1.0 if match else SCHED_MISMATCH
        phase_corr = float(match)
        _in_tol = (ph < PHASE_TOL) or (ph > 1.0 - PHASE_TOL) or (abs(ph - 0.5) < PHASE_TOL)
        hard_phase_fail = bool(HARD_PHASE and not match and self.steps > 15 and not _in_tol)   # grace 0.5 c: старт со стойки
        # «статуя»: если к 2 с root_disp < 0.3 м → terminate (структурно убивает стояние/дёрганье)
        statue_fail = bool(HARD_STATUE and self.steps == 60 and disp_pre < 0.3)
        r_gait = (1.0 if single is not None else 0.0) if GAIT_MODE == 'single' else r_gait_sched
        r_lift = float(np.exp(-((foot_h - LIFT_TARGET) / LIFT_SIGMA) ** 2))
        both = lc and rc
        r_ds = -(1.0 if (both and vfwd > DS_VTHRESH) else 0.0)
        r_shuf = -(1.0 if (foot_h < SHUF_LIFT and vfwd > SHUF_V) else 0.0)
        tilt_pen = -TILT_PEN_W * max(0.0, tilt - TILT_PEN)
        # мировой CoM margin (опорный полигон = концы подошвенных капсул в контакте): exp-таргет 0.02 σ 0.03
        cmargin = float(support_margin(env))
        if not np.isfinite(cmargin):
            r_com = 0.0
        elif COM_MODE == 'linear':
            r_com = float(np.clip(cmargin / COM_SCALE, 0.0, 1.0))
        elif COM_MODE == 'pen':
            # симметрично: margin/scale, clip ±1 → сильный градиент и при отрицательном margin (exp при -.09 мёртв)
            r_com = float(np.clip(cmargin / COM_SCALE, -1.0, 1.0))
        elif COM_MODE == 'onesided':
            # ONE-SIDED PENALTY (приказ 11): только штраф за отрицательный margin, НИКАКОЙ награды за положительный
            r_com = -max(0.0, -cmargin) / COM_SCALE        # = −max(0,−margin)/0.0925 ∈ [−1, 0]; при margin>0 → 0
        else:
            r_com = float(np.exp(-((cmargin - COM_TARGET) / COM_SIGMA) ** 2))
        rew = (W_ALIVE * alive + W_VEL * r_vel * alive + W_UP * r_up * alive + W_GAIT * r_gait * alive
               + W_LIFT * r_lift * alive + W_DS * r_ds + W_SHUF * r_shuf + tilt_pen + W_COM * r_com * alive
               + W_HEAD * r_heading * alive + W_PROG * r_root_prog + W_LOCK * r_lock + W_YAW_RATE * r_yaw_rate
               + W_STALL * r_stall + W_SLIDE * r_slide + r_recover)
        if SOFT_TERM:
            # мягкая терминация (приказ 14): обрываем только при реальном падении
            term = (h < ET_H) or (tilt >= SOFT_TILT and (not np.isfinite(cmargin) or cmargin < SOFT_MARG)) or hard_phase_fail or statue_fail
        else:
            term = (h < ET_H) or (tilt >= TILT_TERM) or hard_phase_fail or statue_fail
        if SLIDE_TERM is not None and slide_v > SLIDE_TERM:
            term = True
        if TERM_MARGIN is not None and np.isfinite(cmargin) and cmargin < TERM_MARGIN:
            term = True
        trunc = (not term) and (env.frame >= env.T - 1 or self.steps >= EP_CAP)
        if self.cur_push is not None:
            cp = self.cur_push
            if float(tilt) > cp['peak']: cp['peak'] = round(float(tilt), 1)
            if self.steps - cp['t0'] >= 60:
                cp['recovered'] = bool((not term) and float(tilt) < 25.0 and h >= ET_H); cp['tilt_after'] = round(float(tilt), 1)
                self.push_log.append(cp); self.cur_push = None
            elif term:
                cp['recovered'] = False; cp['tilt_after'] = round(float(tilt), 1); self.push_log.append(cp); self.cur_push = None
        self.prev_tilt = float(tilt)
        self.obs = env.obs().astype(np.float32)
        self.last = dict(h=h, tilt=tilt, vfwd=vfwd, alive=alive, r_vel=r_vel, r_up=r_up, r_gait=r_gait, r_lift=r_lift,
                         r_ds=r_ds, r_shuf=r_shuf, r_com=r_com, cmargin=cmargin, foot_h=foot_h, n_alt=self.n_alt, lonly=self.lonly, ronly=self.ronly, rew=rew,
                         gait_cycle=bool(self.lonly >= 2 and self.ronly >= 2), both=both, lc=lc, rc=rc,
                         phase=ph, phase_L=phase_L, r_gait_sched=r_gait_sched, phase_corr=phase_corr,
                         dyaw=dyaw, r_heading=r_heading, vprog=vprog, disp=disp, r_root_prog=r_root_prog,
                         r_lock=r_lock, r_yaw_rate=r_yaw_rate, r_stall=r_stall, yaw_rate=yaw_rate,
                         r_slide=r_slide, slide_v=slide_v, n_alt_filt=self.n_alt_filt, r_recover=r_recover,
                         push=(self.cur_push['amp'] if self.cur_push is not None else 0.0))
        return self.obs, float(rew), bool(term), bool(trunc), self.last


def main():
    global W_UP, W_GAIT, W_LIFT, W_DS, W_VEL, W_SHUF, LIFT_TARGET, LIFT_SIGMA, W_COM, EP_CAP, COM_MODE, GAIT_MODE, PHASE_T, V_TARGET, TERM_MARGIN, W_HEAD, VEL_PROG, W_PROG, W_LOCK, W_YAW_RATE, W_STALL, HARD_PHASE, HARD_STATUE, PHASE_TOL, W_SLIDE, SLIDE_VTH, SLIDE_TERM, SOFT_TERM, PUSH_ON, W_REC, TILT_PEN, TILT_PEN_W, PUSH_LO, PUSH_HI, SOFT_TILT, SOFT_MARG
    ap = argparse.ArgumentParser()
    ap.add_argument('--steps', type=int, default=400000)
    ap.add_argument('--rollout', type=int, default=2048)
    ap.add_argument('--epochs', type=int, default=2)
    ap.add_argument('--minibatch', type=int, default=256)
    ap.add_argument('--lr', type=float, default=5e-5)
    ap.add_argument('--lr_floor', type=float, default=1e-7)
    ap.add_argument('--lr_max', type=float, default=5e-4)
    ap.add_argument('--ent', type=float, default=0.005)
    ap.add_argument('--sigma', type=float, default=0.04)
    ap.add_argument('--kl_target', type=float, default=0.08)
    ap.add_argument('--reflex_scale', type=float, default=0.3)
    ap.add_argument('--init', default=os.path.join(BC, 'gate_policy.pt'))
    ap.add_argument('--out', default=os.path.join(BC, 'ppo_vel_shape.pt'))
    ap.add_argument('--prefix', default='ppo_vel_shape')
    ap.add_argument('--seed', type=int, default=0)
    ap.add_argument('--eval_every', type=int, default=50000)
    ap.add_argument('--eval_ep', type=int, default=10)
    ap.add_argument('--clip_mode', default='stand')
    ap.add_argument('--w_up', type=float, default=W_UP)
    ap.add_argument('--w_gait', type=float, default=W_GAIT)
    ap.add_argument('--w_lift', type=float, default=W_LIFT)
    ap.add_argument('--w_ds', type=float, default=W_DS)
    ap.add_argument('--w_vel', type=float, default=W_VEL)
    ap.add_argument('--w_shuf', type=float, default=0.0)
    ap.add_argument('--lift_target', type=float, default=0.07)
    ap.add_argument('--lift_sigma', type=float, default=0.04)
    ap.add_argument('--w_com', type=float, default=0.0)
    ap.add_argument('--com_mode', default='exp')
    ap.add_argument('--gait_mode', default='single')
    ap.add_argument('--phase_T', type=float, default=1.0)
    ap.add_argument('--v_target', type=float, default=0.5)
    ap.add_argument('--term_margin', type=float, default=1.0)
    ap.add_argument('--w_head', type=float, default=0.0)
    ap.add_argument('--vel_prog', type=int, default=0)
    ap.add_argument('--w_prog', type=float, default=0.0)
    ap.add_argument('--w_lock', type=float, default=0.0)
    ap.add_argument('--w_yaw_rate', type=float, default=0.0)
    ap.add_argument('--w_stall', type=float, default=0.0)
    ap.add_argument('--hard_phase', type=int, default=0)
    ap.add_argument('--hard_statue', type=int, default=0)
    ap.add_argument('--phase_tol', type=float, default=0.0)
    ap.add_argument('--w_slide', type=float, default=0.0)
    ap.add_argument('--slide_vth', type=float, default=0.2)
    ap.add_argument('--slide_term', type=float, default=-1.0)
    ap.add_argument('--soft_term', type=int, default=0)
    ap.add_argument('--push', type=int, default=0)
    ap.add_argument('--w_rec', type=float, default=0.0)
    ap.add_argument('--push_lo', type=float, default=5.0)
    ap.add_argument('--push_hi', type=float, default=15.0)
    ap.add_argument('--soft_tilt', type=float, default=35.0)
    ap.add_argument('--soft_marg', type=float, default=-0.15)
    ap.add_argument('--leg_only', type=int, default=0)
    ap.add_argument('--tilt_pen', type=float, default=20.0)
    ap.add_argument('--tilt_pen_w', type=float, default=2.0)
    ap.add_argument('--ep_cap', type=int, default=150)
    ap.add_argument('--stand_clip', default='stand_work_clip.npz')
    args = ap.parse_args()
    W_UP, W_GAIT, W_LIFT, W_DS, W_VEL = args.w_up, args.w_gait, args.w_lift, args.w_ds, args.w_vel
    W_SHUF = args.w_shuf; LIFT_TARGET = args.lift_target; LIFT_SIGMA = args.lift_sigma
    W_COM = args.w_com; EP_CAP = args.ep_cap; COM_MODE = args.com_mode; GAIT_MODE = args.gait_mode; PHASE_T = args.phase_T; V_TARGET = args.v_target
    TERM_MARGIN = None if args.term_margin > 0.5 else args.term_margin
    W_HEAD = args.w_head
    VEL_PROG = bool(args.vel_prog); W_PROG = args.w_prog; W_LOCK = args.w_lock; W_YAW_RATE = args.w_yaw_rate; W_STALL = args.w_stall
    HARD_PHASE = bool(args.hard_phase); HARD_STATUE = bool(args.hard_statue); PHASE_TOL = args.phase_tol
    W_SLIDE = args.w_slide; SLIDE_VTH = args.slide_vth; SLIDE_TERM = None if args.slide_term < 0 else args.slide_term
    SOFT_TERM = bool(args.soft_term); PUSH_ON = bool(args.push); W_REC = args.w_rec
    globals()['LEG_ONLY'] = bool(args.leg_only)
    globals()['PUSH_LO'] = args.push_lo; globals()['PUSH_HI'] = args.push_hi
    globals()['SOFT_TILT'] = args.soft_tilt; globals()['SOFT_MARG'] = args.soft_marg
    TILT_PEN = args.tilt_pen; TILT_PEN_W = args.tilt_pen_w
    torch.manual_seed(args.seed); np.random.seed(args.seed)
    rng = np.random.default_rng(args.seed)
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= args.reflex_scale; r.damper *= args.reflex_scale; r.vest_k *= args.reflex_scale
    if args.leg_only:
        names = [env.m.actuator(i).name for i in range(env.m.nu)]
        mask = np.array([('_leg_' in n or '_Knee_' in n or '_Foot_' in n) for n in names], dtype=bool)
        globals()['LEG_MASK'] = mask
        print('LEG-ONLY: %d/%d actuators active: %s' % (int(mask.sum()), len(names), [n for n, k in zip(names, mask) if k]), flush=True)
    print('SHAPED PPO: obs %d | W_VEL %.2f W_UP %.2f W_ALIVE %.2f W_GAIT %.2f W_LIFT %.2f W_DS %.2f | tilt_term %.0f | clip %s | gait_mode %s T %.2f w_com %.2f com_mode %s | w_slide %.2f slide_term %s w_prog %.2f w_lock %.2f | soft_term %s push %s w_rec %.2f tilt_pen %.0f | soft_tilt %.0f soft_marg %.2f push %.0f-%.0f' % (
        OBS_DIM, W_VEL, W_UP, W_ALIVE, W_GAIT, W_LIFT, W_DS, TILT_TERM, args.clip_mode, GAIT_MODE, PHASE_T, W_COM, COM_MODE, W_SLIDE, SLIDE_TERM, W_PROG, W_LOCK, SOFT_TERM, PUSH_ON, W_REC, TILT_PEN, SOFT_TILT, SOFT_MARG, PUSH_LO, PUSH_HI), flush=True)
    cands = json.load(open(os.path.join(BC, 'stable_candidates_v2.json'), encoding='utf-8'))['selected_clips']
    rows_walk = [{'clip_id': c['clip_id'], 'npz': c['npz'], 'dataset': c['dataset']} for c in cands]
    rows_stand = [{'clip_id': 'stand_work', 'npz': os.path.join(BC, args.stand_clip), 'dataset': 'SOMA'}]
    rows = rows_walk if args.clip_mode == 'walk' else (rows_stand if args.clip_mode == 'stand' else rows_walk + rows_stand)

    ck = torch.load(args.init, weights_only=False)
    actor = Policy(OBS_DIM, 48, 256)
    actor.load_state_dict({k: v for k, v in ck['state_dict'].items() if k != 'log_std'}, strict=False)
    actor.log_std = nn.Parameter(torch.full((48,), float(np.log(args.sigma))))
    critic = Critic(OBS_DIM)
    opt = torch.optim.Adam(list(actor.parameters()) + list(critic.parameters()), lr=args.lr)
    roll = ShapedRoll(env, rows, rng); roll.reset(rows)
    n_iter = args.steps // args.rollout
    logs = []; evlog = []; t0 = time.time()

    def eval_policy(n_ep=10):
        sv = []; vf = []; tl = []; gc = []; al = []; dist = []; lifts = []; fr = []; nalt = []; cms = []; pcs = []; vps = []; lks = []; sls = []; naf = []
        tmax = []; rec_n = []; rec_ok = []; rec_pk = []
        for e in range(n_ep):
            ob = roll.reset(rows)
            vv = []; tt = []; ss = 0; lift = []; sl_ep = []
            while True:
                with torch.no_grad():
                    a = actor(torch.as_tensor(ob[None], dtype=torch.float32)).numpy()[0]
                ob, rew, term, trunc, info = roll.step(a)
                vv.append(info['vfwd']); tt.append(info['tilt']); lift.append(info['foot_h']); cms.append(info.get('cmargin', 0.0)); ss += 1
                pcs.append(info.get('phase_corr', 0.0)); vps.append(info.get('vprog', 0.0)); lks.append(info.get('r_lock', 0.0)); sl_ep.append(info.get('slide_v', 0.0))
                if term or trunc: break
            sls.append(float(np.mean(sl_ep)) if sl_ep else 0.0); naf.append(roll.n_alt_filt)
            tmax.append(float(np.max(tt)))
            pl = [p for p in roll.push_log if 'recovered' in p]
            rec_n.append(len(pl)); rec_ok.append(sum(1 for p in pl if p['recovered'])); rec_pk.append(float(np.max([p['peak'] for p in pl])) if pl else 0.0)
            sv.append(ss / 30.0); vf.append(float(np.mean(vv))); tl.append(float(np.mean(tt)))
            dist.append(float(np.linalg.norm(env.d.qpos[[0, 2]] - roll.pos0)))
            gc.append(bool(info['gait_cycle'])); nalt.append(info['n_alt']); lifts.append(float(np.max(lift)))
            fr.append(bool(ss > 45 and dist[-1] < 0.05))
        return dict(surv_mean=round(float(np.mean(sv)), 2), vfwd_mean=round(float(np.mean(vf)), 3),
                    cmargin_mean=round(float(np.mean(cms)) if cms else 0.0, 4), phase_corr=round(float(np.mean(pcs)) if pcs else 0.0, 3),
                    root_disp=round(float(np.linalg.norm(env.d.qpos[[0, 2]] - roll.pos0)), 3),
                    vprog_mean=round(float(np.mean(vps)) if vps else 0.0, 3), lock_mean=round(float(np.mean(lks)) if lks else 0.0, 3),
                    tilt_mean=round(float(np.mean(tl)), 1), gait_cycle_frac=round(float(np.mean(gc)), 2),
                    alt_mean=round(float(np.mean(nalt)), 1), foot_lift_max=round(float(np.mean(lifts)), 3),
                    dist_mean=round(float(np.mean(dist)), 2), frozen_frac=round(float(np.mean(fr)), 2),
                    slide_mean=round(float(np.mean(sls)) if sls else 0.0, 3), slide_max=round(float(np.max([x for x in sls])) if sls else 0.0, 3),
                    alt_filt_mean=round(float(np.mean(naf)) if naf else 0.0, 1),
                    tilt_max=round(float(np.max(tmax)) if tmax else 0.0, 1),
                    recovery_rate=round(float(sum(rec_ok) / max(1, sum(rec_n))), 3),
                    n_pushes=int(sum(rec_n)), push_peak=round(float(np.mean(rec_pk)) if rec_pk else 0.0, 1),
                    success=bool(np.mean(sv) >= 3.0 and np.mean(vf) >= 0.4 and np.mean(gc) >= 0.5 and np.mean(lifts) >= 0.05 and np.mean(tl) <= 15.0))

    for it in range(n_iter):
        gstep = (it + 1) * args.rollout
        OB = []; AC = []; LP = []; RW = []; TERM = []; VA = []; INF = []
        for st in range(args.rollout):
            ob = torch.as_tensor(roll.obs[None], dtype=torch.float32)
            with torch.no_grad():
                mu = actor(ob); sd = actor.log_std.exp()
                a = torch.distributions.Normal(mu, sd).sample(); v = critic(ob)
            a_np = a.numpy()[0]
            with torch.no_grad():
                lp = torch.distributions.Normal(mu, sd).log_prob(torch.as_tensor(a_np[None], dtype=torch.float32)).sum(-1)
            nobs, rew, term, trunc, info = roll.step(a_np)
            OB.append(ob.numpy()[0]); AC.append(a_np.copy()); LP.append(float(lp)); RW.append(rew)
            TERM.append(term or trunc); VA.append(float(v)); INF.append(info)
            if term or trunc: roll.reset(rows)
        with torch.no_grad():
            last_v = float(critic(torch.as_tensor(roll.obs[None], dtype=torch.float32)))
        OB = np.asarray(OB, np.float32); AC = np.asarray(AC, np.float32)
        LP = np.asarray(LP); RW = np.asarray(RW); TERM = np.asarray(TERM); VA = np.asarray(VA)
        adv = np.zeros(args.rollout); gae = 0.0
        for i in reversed(range(args.rollout)):
            nv = last_v if i == args.rollout - 1 else VA[i + 1]
            if TERM[i]: nv = 0.0
            delta = RW[i] + 0.99 * nv - VA[i]
            gae = delta + 0.99 * 0.95 * (0.0 if TERM[i] else gae)
            adv[i] = gae
        adv = (adv - adv.mean()) / (adv.std() + 1e-8); ret = adv + VA
        idxs = np.arange(args.rollout); _kls = []
        for ep in range(args.epochs):
            rng.shuffle(idxs)
            for s in range(0, args.rollout, args.minibatch):
                mb = idxs[s:s + args.minibatch]
                ob = torch.from_numpy(OB[mb]); ac = torch.from_numpy(AC[mb]); old = torch.from_numpy(LP[mb])
                advb = torch.from_numpy(adv[mb]); retb = torch.from_numpy(ret[mb])
                mu = actor(ob)
                if not torch.isfinite(mu).all(): opt.zero_grad(); continue
                dist = torch.distributions.Normal(mu, actor.log_std.exp())
                nl = dist.log_prob(ac).sum(-1); logr = nl - old; ratio = logr.exp()
                with torch.no_grad():
                    kl = float(((ratio - 1) - logr).mean())
                    if not np.isfinite(kl): kl = 0.0
                s1 = ratio * advb; s2 = torch.clamp(ratio, 0.8, 1.2) * advb
                pi = -torch.min(s1, s2).mean(); v = critic(ob); vl = ((v - retb) ** 2).mean()
                loss = pi + 0.5 * vl - args.ent * dist.entropy().sum(-1).mean()
                if not torch.isfinite(loss): opt.zero_grad(); continue
                snap = [p.detach().clone() for p in list(actor.parameters()) + list(critic.parameters())]
                opt.zero_grad(); loss.backward()
                gn = torch.nn.utils.clip_grad_norm_(list(actor.parameters()) + list(critic.parameters()), 1.0)
                if not torch.isfinite(gn):
                    with torch.no_grad():
                        for p, o in zip(list(actor.parameters()) + list(critic.parameters()), snap): p.copy_(o)
                    opt.zero_grad(); continue
                opt.step()
                if not all(torch.isfinite(p).all() for p in list(actor.parameters()) + list(critic.parameters())):
                    with torch.no_grad():
                        for p, o in zip(list(actor.parameters()) + list(critic.parameters()), snap): p.copy_(o)
                    opt.zero_grad(); continue
                _kls.append(kl)
                if kl > 1.5 * args.kl_target: break
            if _kls and _kls[-1] > 1.5 * args.kl_target: break
        mkl = float(np.mean(_kls)) if _kls else 0.0
        if mkl > 1.0 * args.kl_target: args.lr = max(args.lr_floor, args.lr * 0.7)
        elif mkl < 0.5 * args.kl_target: args.lr = min(args.lr_max, args.lr * 1.15)
        for g in opt.param_groups: g['lr'] = args.lr
        rec = dict(it=it, step=gstep, rew=float(RW.mean()), kl=mkl, lr=args.lr,
                   vfwd=float(np.mean([x['vfwd'] for x in INF])), alive=float(np.mean([x['alive'] for x in INF])),
                   r_vel=float(np.mean([x['r_vel'] for x in INF])), r_up=float(np.mean([x['r_up'] for x in INF])),
                   r_gait=float(np.mean([x['r_gait'] for x in INF])), r_lift=float(np.mean([x['r_lift'] for x in INF])),
                   r_ds=float(np.mean([x['r_ds'] for x in INF])), foot_h=float(np.mean([x['foot_h'] for x in INF])),
                   cmargin=float(np.mean([x.get('cmargin', 0.0) for x in INF])), r_com=float(np.mean([x.get('r_com', 0.0) for x in INF])),
                   phase_corr=float(np.mean([x.get('phase_corr', 0.0) for x in INF])), r_heading=float(np.mean([x.get('r_heading', 0.0) for x in INF])),
                   slide_v=float(np.mean([x.get('slide_v', 0.0) for x in INF])), r_slide=float(np.mean([x.get('r_slide', 0.0) for x in INF])))
        logs.append(rec)
        if it % 5 == 0:
            print('it %3d step %6d rew %.3f kl %.4f lr %.1e | vfwd %.3f lift %.3f r_lift %.3f r_gait %.3f r_ds %.3f | t %.0fs' % (
                it, gstep, rec['rew'], mkl, args.lr, rec['vfwd'], rec['foot_h'], rec['r_lift'], rec['r_gait'], rec['r_ds'], time.time() - t0), flush=True)
        payload = dict(state_dict=actor.state_dict(), critic=critic.state_dict(), obs_dim=OBS_DIM, act_dim=48, hidden=256,
                       log_std=actor.log_std.detach().numpy().tolist(), iter=it + 1, global_step=gstep, sigma=args.sigma,
                       note='ppo_vel_shape: gait shaping (foot_lift .6 target 7cm, continuous gait .4, ds -.4, up .6, tilt_term 25) on g1gain_sole')
        torch.save(payload, args.out)
        if gstep % 100000 < args.rollout:
            torch.save(payload, args.out.replace('.pt', '_ck%dk.pt' % (gstep // 1000)))
        json.dump(logs, open(os.path.join(BC, args.prefix + '_log.json'), 'w'), indent=1)
        if gstep % args.eval_every < args.rollout or it == n_iter - 1:
            ev = eval_policy(args.eval_ep)
            evlog.append(dict(step=gstep, **ev))
            json.dump(evlog, open(os.path.join(BC, args.prefix + '_slices.json'), 'w'), indent=1)
            print('  EVAL@%d surv %.2f vfwd %.3f tilt %.1f gait_cycle %.2f alt %.1f foot_lift %.3f dist %.2f frozen %.2f | success %s | kl %.4f' % (
                gstep, ev['surv_mean'], ev['vfwd_mean'], ev['tilt_mean'], ev['gait_cycle_frac'], ev['alt_mean'],
                ev['foot_lift_max'], ev['dist_mean'], ev['frozen_frac'], ev['success'], mkl), flush=True)
    print('done')


if __name__ == '__main__':
    main()
