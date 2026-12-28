"""ppo_vel_shape_v2.py — приказ 28.12: Reward v2 — masked gait/lift, линейные штрафы,
вероятностная терминация, timing-штраф, pushes в основном ране.

Отличия от stage2e (ppo_vel_shape.py) / post-MVP (архив):
  1) VELOCITY MASK: |vprog| < 0.1 м/с -> r_gait = r_lift = r_timing = 0 (не награждаем шаг/подъём на месте);
  2) ЛИНЕЙНЫЕ штрафы: r_tilt = −W_TILT·tilt/60° (весь диапазон), r_slide = −W_SLIDE·max(0,slide_v−0.1),
     r_ds = −1 if (both ∧ vprog>0.1) (вес .4);
  3) ВЕРОЯТНОСТНАЯ терминация: tilt>20° -> terminate с p=.3/шаг; tilt>40° ∧ cmargin<−.2 -> p=1; h<.6 -> 1;
     жёсткой терминации tilt>=25° НЕТ;
  4) TIMING: phase=(t mod T)/T, T=1.1 c; 0–.5 -> опора L, .5–1 -> R; совпал -> +.3, не совпал -> −.5
     (вес 1.0; masked при |vprog|<.1);
  5) PUSHES 2–5 Н·с на торс (root xz) каждые 1–2 с с первого шага, в основном ране;
  6) Остальное: r_vel 1.0 (проекция на heading0, target .3), one-sided r_com .5 (только штраф за margin<0),
     root-progress .4, yaw-lock .6, yaw-rate .15, alive .5, up .3, cap 15 с, σ .04, lr 5e-5, KL .08,
     init stage2e ck200k, 800k.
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
TILT_TERM = 25.0          # НЕ используется как жёсткая терминация (см. PT_*); оставлен для совместимости
TILT_LIN_W = 0.4          # вес линейного штрафа −w·tilt/60°
# ВЕСА ПЕРЕСЧИТАНЫ по задаче 0 (приказные дали СТОП: стояние 1.295 > шаг .887-.1.239)
# см. Docs/REWARD_V2_ARITH.md, Data/bc/reward_v2_arith_reweight.json (gap .177)
W_ALIVE, W_VEL, W_UP = 0.5, 2.0, 0.1
W_GAIT, W_LIFT, W_DS, W_SHUF = 3.0, 4.0, 0.4, 0.25
W_COM, W_PROG, W_LOCK, W_YAW_RATE, W_STALL = 0.5, 1.5, 0.6, 0.15, 0.0
W_TIMING, W_SLIDE = 1.0, 0.8
V_TARGET = 0.3
LIFT_TARGET, LIFT_SIGMA = 0.045, 0.025
SHUF_LIFT, SHUF_V = 0.015, 0.05
V_MASK = 0.1              # velocity mask: |vprog|<V_MASK -> gait/lift/timing = 0
V_WIN = 15                # (не используется; маска мгновенная по |vprog|, как в приказе)
DS_VTHRESH = 0.1
SLIDE_VTH = 0.1
COM_SCALE = 0.0925
PHASE_T = 1.1             # с (приказ: T=1.1)
TIMING_GOOD, TIMING_BAD = 0.3, -0.5
PT_TILT, PT_P = 20.0, 0.3
PT_TILT_HI, PT_MARG_HI = 40.0, -0.2
PUSH_ON = True
PUSH_LO, PUSH_HI = 2.0, 5.0
EP_CAP = 450
MASS_C = 96.74


def term_prob(tilt, cmargin, h):
    """вероятность терминации на этом шаге (0..1) по reward v2."""
    if h < ET_H:
        return 1.0
    p = 0.0
    if tilt > PT_TILT:
        p = PT_P
    if tilt > PT_TILT_HI and np.isfinite(cmargin) and cmargin < PT_MARG_HI:
        p = 1.0
    return p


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
        self.v_ema = 0.0
        self.pos_hist = []
        self.cur_push = None; self.push_log = []
        self.push_at = (float(rng.uniform(0.8, 1.4)) * 30.0) if PUSH_ON else None
        return self.obs

    def _foot_heights(self):
        env = self.env
        ys = env._sole_heights(env.d)
        names = env.m.geom
        l = [ys[i] for i, g in enumerate(env._sole) if 'Left' in names(g).name]
        r = [ys[i] for i, g in enumerate(env._sole) if 'Right' in names(g).name]
        return float(np.min(l)), float(np.min(r))

    def step(self, a):
        env = self.env
        # ---- pushes 2–5 Н·с на торс (root xz), каждые 1–2 с, с первого шага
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
        vprog = vx * float(np.sin(self.yaw0)) + vz * float(np.cos(self.yaw0))    # проекция на НАЧАЛЬНЫЙ курс
        vfwd = vx * np.sin(yaw) + vz * np.cos(yaw)
        hl, hr = self._foot_heights()
        foot_h = max(hl, hr)
        alive = 1.0 if h >= ET_H else 0.0
        r_vel = float(np.clip(1.0 - abs(vprog - V_TARGET) / V_TARGET, 0.0, 1.0))
        r_up = float(np.clip(1.0 - tilt / 60.0, 0.0, 1.0))
        dyaw = float(np.arctan2(np.sin(yaw - self.yaw0), np.cos(yaw - self.yaw0)))
        _p = env.d.qpos[[0, 2]]
        disp = float(np.linalg.norm(_p - self.pos0))
        r_root_prog = float(np.clip((disp - self.prev_disp) / (0.5 * env.dt_ctrl), -1.0, 1.0))
        self.prev_disp = disp
        r_lock = float(np.exp(-(dyaw / 0.3) ** 2))
        yaw_rate = float(env.d.qvel[4])
        r_yaw_rate = -yaw_rate * yaw_rate
        r_stall = -(1.0 if (self.steps > 60 and vprog < 0.1) else 0.0)
        lc, rc = foot_contacts(env)
        single = 'L' if (lc and not rc) else ('R' if (rc and not lc) else None)
        if lc and not rc: self.lonly += 1
        if rc and not lc: self.ronly += 1
        if single is not None:
            if self.last_single is not None and single != self.last_single:
                self.n_alt += 1
            self.last_single = single
        # ---- slide: скорость sole-геом в xz для стопы В КОНТАКТЕ
        gpos = env.d.geom_xpos.copy()
        fsL = fsR = 0.0
        if self.prev_gpos is not None:
            for gi in env._sole:
                nm = env.m.geom(gi).name
                dv = np.hypot(gpos[gi][0] - self.prev_gpos[gi][0], gpos[gi][2] - self.prev_gpos[gi][2]) / env.dt_ctrl
                if 'Left' in nm: fsL = max(fsL, dv)
                else: fsR = max(fsR, dv)
        self.prev_gpos = gpos
        slide_v = max(fsL if lc else 0.0, fsR if rc else 0.0)
        r_slide = -(max(0.0, slide_v - SLIDE_VTH))
        # ---- alt filtered (>5 кадров single-support)
        if single is not None:
            if single == self.seg_label: self.seg_len += 1
            else:
                if self.seg_label is not None and self.seg_len > 5:
                    if self.last_seg_done is not None and self.last_seg_done != self.seg_label: self.n_alt_filt += 1
                    self.last_seg_done = self.seg_label
                self.seg_label = single; self.seg_len = 1
        else:
            if self.seg_label is not None and self.seg_len > 5:
                if self.last_seg_done is not None and self.last_seg_done != self.seg_label: self.n_alt_filt += 1
                self.last_seg_done = self.seg_label
            self.seg_label = None; self.seg_len = 0
        # ---- TIMING: phase T=1.1 c, 0-.5 -> опора L, .5-1 -> R; совпал +.3, не совпал -.5
        ph = (self.steps / 30.0) % PHASE_T / PHASE_T
        phase_L = ph < 0.5
        expect = 'L' if phase_L else 'R'
        timing_match = (single == expect)
        r_timing = TIMING_GOOD if timing_match else TIMING_BAD
        # ---- MASK: |vprog| < V_MASK -> r_gait/r_lift/r_timing = 0
        self.v_ema = 0.9 * self.v_ema + 0.1 * vprog
        v_win = vprog  # не используется (маска по мгновенному |vprog|)
        moving = abs(vprog) >= V_MASK
        r_gait = (1.0 if single is not None else 0.0) if moving else 0.0
        r_lift = float(np.exp(-((foot_h - LIFT_TARGET) / LIFT_SIGMA) ** 2)) if moving else 0.0
        r_timing = r_timing if moving else 0.0
        both = lc and rc
        r_ds = -(1.0 if (both and vprog > DS_VTHRESH) else 0.0)
        r_shuf = -(1.0 if (foot_h < SHUF_LIFT and vprog > SHUF_V) else 0.0)
        r_tilt = -TILT_LIN_W * float(tilt) / 60.0
        cmargin = float(support_margin(env))
        r_com = (-max(0.0, -cmargin) / COM_SCALE) if np.isfinite(cmargin) else 0.0
        rew = (W_ALIVE * alive + W_VEL * r_vel * alive + W_UP * r_up * alive + W_GAIT * r_gait * alive
               + W_LIFT * r_lift * alive + W_DS * r_ds + W_SHUF * r_shuf + W_COM * r_com * alive
               + W_PROG * r_root_prog + W_LOCK * r_lock + W_YAW_RATE * r_yaw_rate + W_STALL * r_stall
               + W_SLIDE * r_slide + W_TIMING * r_timing + r_tilt)
        # ---- вероятностная терминация
        pterm = term_prob(float(tilt), cmargin, h)
        term = bool(self.rng.random() < pterm) if pterm < 1.0 else True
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
        self.last = dict(h=h, tilt=tilt, vprog=vprog, vfwd=vfwd, alive=alive, r_vel=r_vel, r_up=r_up,
                         r_gait=r_gait, r_lift=r_lift, r_timing=r_timing, timing_match=bool(timing_match),
                         r_ds=r_ds, r_shuf=r_shuf, r_com=r_com, cmargin=cmargin, r_tilt=r_tilt,
                         foot_h=foot_h, n_alt=self.n_alt, lonly=self.lonly, ronly=self.ronly, rew=rew,
                         gait_cycle=bool(self.lonly >= 2 and self.ronly >= 2), both=both, lc=lc, rc=rc,
                         phase=ph, phase_L=phase_L, dyaw=dyaw, disp=disp, r_root_prog=r_root_prog,
                         r_lock=r_lock, r_yaw_rate=r_yaw_rate, r_stall=r_stall, yaw_rate=yaw_rate,
                         r_slide=r_slide, slide_v=slide_v, n_alt_filt=self.n_alt_filt, moving=bool(moving),
                         v_ema=float(self.v_ema), v_win=float(v_win),
                         push=(self.cur_push['amp'] if self.cur_push is not None else 0.0),
                         absent=bool(term))
        return self.obs, float(rew), bool(term), bool(trunc), self.last


def main():
    global W_UP, W_GAIT, W_LIFT, W_DS, W_VEL, W_SHUF, LIFT_TARGET, LIFT_SIGMA, W_COM, EP_CAP
    global W_PROG, W_LOCK, W_YAW_RATE, W_STALL, W_SLIDE, SLIDE_VTH, W_TIMING, W_TILT, TILT_LIN_W
    global PHASE_T, V_TARGET, V_MASK, PUSH_ON, PUSH_LO, PUSH_HI, PT_TILT, PT_P, PT_TILT_HI, PT_MARG_HI, TIMING_GOOD, TIMING_BAD
    ap = argparse.ArgumentParser()
    ap.add_argument('--steps', type=int, default=800000)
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
    ap.add_argument('--init', default=os.path.join(BC, 'ppo_vel_shape_2e_ck200k.pt'))
    ap.add_argument('--out', default=os.path.join(BC, 'ppo_vel_shape_v2.pt'))
    ap.add_argument('--prefix', default='ppo_vel_shape_v2')
    ap.add_argument('--seed', type=int, default=0)
    ap.add_argument('--eval_every', type=int, default=100000)
    ap.add_argument('--eval_ep', type=int, default=30)
    ap.add_argument('--stand_clip', default='stand_work_clip_15s.npz')
    ap.add_argument('--w_up', type=float, default=W_UP)
    ap.add_argument('--w_gait', type=float, default=W_GAIT)
    ap.add_argument('--w_lift', type=float, default=W_LIFT)
    ap.add_argument('--w_ds', type=float, default=W_DS)
    ap.add_argument('--w_vel', type=float, default=W_VEL)
    ap.add_argument('--w_shuf', type=float, default=W_SHUF)
    ap.add_argument('--w_com', type=float, default=W_COM)
    ap.add_argument('--w_prog', type=float, default=W_PROG)
    ap.add_argument('--w_lock', type=float, default=W_LOCK)
    ap.add_argument('--w_yaw_rate', type=float, default=W_YAW_RATE)
    ap.add_argument('--w_stall', type=float, default=W_STALL)
    ap.add_argument('--w_slide', type=float, default=W_SLIDE)
    ap.add_argument('--w_timing', type=float, default=W_TIMING)
    ap.add_argument('--w_tilt', type=float, default=TILT_LIN_W)
    ap.add_argument('--w_rec', type=float, default=0.0)
    ap.add_argument('--phase_T', type=float, default=PHASE_T)
    ap.add_argument('--v_target', type=float, default=V_TARGET)
    ap.add_argument('--v_mask', type=float, default=V_MASK)
    ap.add_argument('--lift_target', type=float, default=LIFT_TARGET)
    ap.add_argument('--lift_sigma', type=float, default=LIFT_SIGMA)
    ap.add_argument('--slide_vth', type=float, default=SLIDE_VTH)
    ap.add_argument('--push_lo', type=float, default=PUSH_LO)
    ap.add_argument('--push_hi', type=float, default=PUSH_HI)
    ap.add_argument('--no_push', type=int, default=0)
    ap.add_argument('--pt_tilt', type=float, default=PT_TILT)
    ap.add_argument('--pt_p', type=float, default=PT_P)
    ap.add_argument('--pt_tilt_hi', type=float, default=PT_TILT_HI)
    ap.add_argument('--pt_marg_hi', type=float, default=PT_MARG_HI)
    args = ap.parse_args()
    W_UP, W_GAIT, W_LIFT, W_DS, W_VEL = args.w_up, args.w_gait, args.w_lift, args.w_ds, args.w_vel
    W_SHUF, LIFT_TARGET, LIFT_SIGMA = args.w_shuf, args.lift_target, args.lift_sigma
    W_COM, W_PROG, W_LOCK, W_YAW_RATE, W_STALL = args.w_com, args.w_prog, args.w_lock, args.w_yaw_rate, args.w_stall
    W_SLIDE, SLIDE_VTH, W_TIMING, TILT_LIN_W = args.w_slide, args.slide_vth, args.w_timing, args.w_tilt
    PHASE_T, V_TARGET, V_MASK = args.phase_T, args.v_target, args.v_mask
    PUSH_ON = not bool(args.no_push); PUSH_LO, PUSH_HI = args.push_lo, args.push_hi
    PT_TILT, PT_P, PT_TILT_HI, PT_MARG_HI = args.pt_tilt, args.pt_p, args.pt_tilt_hi, args.pt_marg_hi
    torch.manual_seed(args.seed); np.random.seed(args.seed)
    rng = np.random.default_rng(args.seed)
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= args.reflex_scale; r.damper *= args.reflex_scale; r.vest_k *= args.reflex_scale
    print('V2 PPO: obs %d | W_VEL %.2f W_UP %.2f W_ALIVE %.2f W_GAIT %.2f W_LIFT %.2f W_DS %.2f W_SLIDE %.2f W_TIMING %.2f W_TILT %.2f | '
          'mask |vprog|<%.2f | phase T %.2f | pt tilt>%.0f p %.2f, tilt>%.0f&marg<%.2f p1 | push %s %.1f-%.1f | cap %d | init %s' % (
              OBS_DIM, W_VEL, W_UP, W_ALIVE, W_GAIT, W_LIFT, W_DS, W_SLIDE, W_TIMING, TILT_LIN_W, V_MASK, PHASE_T,
              PT_TILT, PT_P, PT_TILT_HI, PT_MARG_HI, PUSH_ON, PUSH_LO, PUSH_HI, EP_CAP, os.path.basename(args.init)), flush=True)
    rows = [{'clip_id': 'stand_work', 'npz': os.path.join(BC, args.stand_clip), 'dataset': 'SOMA'}]
    ck = torch.load(args.init, weights_only=False)
    actor = Policy(OBS_DIM, 48, 256)
    actor.load_state_dict({k: v for k, v in ck['state_dict'].items() if k != 'log_std'}, strict=False)
    actor.log_std = nn.Parameter(torch.full((48,), float(np.log(args.sigma))))
    critic = Critic(OBS_DIM)
    opt = torch.optim.Adam(list(actor.parameters()) + list(critic.parameters()), lr=args.lr)
    roll = ShapedRoll(env, rows, rng); roll.reset(rows)
    n_iter = args.steps // args.rollout
    logs = []; evlog = []; t0 = time.time()

    def honest_disp(root_hist, singles):
        """root-сдвиг только в кадрах, принадлежащих single-support сегментам длиной >5 кадров."""
        n = len(singles); seg_ok = [False] * n
        i = 0
        while i < n:
            if singles[i] is None:
                i += 1; continue
            j = i
            while j < n and singles[j] == singles[i]: j += 1
            if (j - i) > 5:
                for k in range(i, j): seg_ok[k] = True
            i = j
        tot = 0.0
        for k in range(1, n):
            if seg_ok[k]:
                tot += float(np.linalg.norm(root_hist[k] - root_hist[k - 1]))
        return tot

    def eval_policy(n_ep=30, record=False, push=False):
        """30 детерминированных эпизодов (отдельный roll, seed 7000+ep, frame=0);
        record=True -> кадры для GIF (без push); push=True -> recovery% с толчками 2-5 Н·с."""
        global PUSH_ON
        sv = []; vf = []; tl = []; tmax = []; naf = []; lifts = []; sls = []; frz = []; tmatch_all = []; tmatch_mov = []
        honest = []; rec_n = 0; rec_ok = 0; disp_all = []
        recs = []
        _push_saved = PUSH_ON
        PUSH_ON = bool(push)
        for e in range(n_ep):
            eroll = ShapedRoll(env, rows, np.random.default_rng(7000 + e))
            ob = eroll.reset(rows)
            vv = []; tt = []; ss = 0; lift = []; sl_ep = []; match = []; match_mov = []
            root_hist = []; singles = []
            eps_rec = []
            for k in range(EP_CAP):
                with torch.no_grad():
                    a = actor(torch.as_tensor(ob[None], dtype=torch.float32)).numpy()[0]
                ob, rew, term, trunc, info = eroll.step(a)
                vv.append(info['vprog']); tt.append(info['tilt']); lift.append(info['foot_h']); ss += 1
                sl_ep.append(info['slide_v']); match.append(1.0 if info['timing_match'] else 0.0)
                if info['moving']: match_mov.append(1.0 if info['timing_match'] else 0.0)
                root_hist.append(env.d.qpos[[0, 2]].copy())
                lc, rc = info['lc'], info['rc']
                singles.append('L' if (lc and not rc) else ('R' if (rc and not lc) else None))
                if record:
                    pos, quat, _, _ = env.model_state()
                    eps_rec.append((np.asarray(pos).copy(), np.asarray(quat).copy(), env.d.qpos[0:3].copy(),
                                    float(env.d.qpos[1]), int(env.policy_ncon()), float(info['vprog']),
                                    float(info['tilt']), int(eroll.n_alt_filt), bool(info['alive'])))
                if term or trunc: break
            sv.append(ss / 30.0); vf.append(float(np.mean(vv))); tl.append(float(np.mean(tt)))
            tmax.append(float(np.max(tt))); naf.append(eroll.n_alt_filt)
            lifts.append(float(np.max(lift))); sls.append(float(np.mean(sl_ep)))
            disp_all.append(float(np.linalg.norm(env.d.qpos[[0, 2]] - eroll.pos0)))
            honest.append(honest_disp(root_hist, singles))
            frz.append(bool(ss > 45 and disp_all[-1] < 0.05))
            tmatch_all.append(float(np.mean(match)) if match else 0.0)
            tmatch_mov.append(float(np.mean(match_mov)) if match_mov else 0.0)
            if record: recs.append(dict(frames=eps_rec, surv=ss / 30.0, vfwd=float(np.mean(vv)), disp=disp_all[-1]))
            pl = [p for p in eroll.push_log if 'recovered' in p]
            rec_n += len(pl); rec_ok += sum(1 for p in pl if p['recovered'])
        PUSH_ON = _push_saved
        ev = dict(surv_mean=round(float(np.mean(sv)), 2), vfwd_heading=round(float(np.mean(vf)), 3),
                  disp_mean=round(float(np.mean(disp_all)), 2), disp_honest_mean=round(float(np.mean(honest)), 2),
                  tilt_mean=round(float(np.mean(tl)), 1), tilt_max=round(float(np.max(tmax)), 1),
                  alt_filt_mean=round(float(np.mean(naf)), 1),
                  foot_lift_max=round(float(np.mean(lifts)), 3),
                  slide_mean=round(float(np.mean(sls)), 3),
                  frozen_frac=round(float(np.mean(frz)), 2),
                  timing_ok=round(float(np.mean(tmatch_all)), 2),
                  timing_ok_moving=round(float(np.mean(tmatch_mov)), 2) if tmatch_mov else 0.0,
                  recovery_rate=round(rec_ok / max(1, rec_n), 3), n_pushes=int(rec_n))
        return ev, recs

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
                   vfwd=float(np.mean([x['vprog'] for x in INF])), alive=float(np.mean([x['alive'] for x in INF])),
                   r_vel=float(np.mean([x['r_vel'] for x in INF])), r_up=float(np.mean([x['r_up'] for x in INF])),
                   r_gait=float(np.mean([x['r_gait'] for x in INF])), r_lift=float(np.mean([x['r_lift'] for x in INF])),
                   r_timing=float(np.mean([x['r_timing'] for x in INF])), r_ds=float(np.mean([x['r_ds'] for x in INF])),
                   r_tilt=float(np.mean([x['r_tilt'] for x in INF])), r_slide=float(np.mean([x['r_slide'] for x in INF])),
                   r_com=float(np.mean([x['r_com'] for x in INF])), r_lock=float(np.mean([x['r_lock'] for x in INF])),
                   slide_v=float(np.mean([x['slide_v'] for x in INF])), foot_h=float(np.mean([x['foot_h'] for x in INF])),
                   timing_ok=float(np.mean([1.0 if x['timing_match'] else 0.0 for x in INF])),
                   moving=float(np.mean([1.0 if x['moving'] else 0.0 for x in INF])))
        logs.append(rec)
        if it % 5 == 0:
            print('it %3d step %6d rew %.3f kl %.4f lr %.1e | vfwd %.3f lift %.3f r_lift %.3f r_gait %.3f timing %.3f | t %.0fs' % (
                it, gstep, rec['rew'], mkl, args.lr, rec['vfwd'], rec['foot_h'], rec['r_lift'], rec['r_gait'], rec['r_timing'], time.time() - t0), flush=True)
        payload = dict(state_dict=actor.state_dict(), critic=critic.state_dict(), obs_dim=OBS_DIM, act_dim=48, hidden=256,
                       log_std=actor.log_std.detach().numpy().tolist(), iter=it + 1, global_step=gstep, sigma=args.sigma,
                       note='ppo_vel_shape_v2: masked gait/lift, linear tilt/slide, prob-term, timing, pushes')
        torch.save(payload, args.out)
        if gstep % 100000 < args.rollout:
            torch.save(payload, args.out.replace('.pt', '_ck%dk.pt' % (gstep // 1000)))
        json.dump(logs, open(os.path.join(BC, args.prefix + '_log.json'), 'w'), indent=1)
        if gstep % args.eval_every < args.rollout or it == n_iter - 1:
            ev, recs = eval_policy(args.eval_ep, record=True)
            ev_push, _ = eval_policy(min(10, args.eval_ep), push=True)   # recovery% с толчками 2-5 Н·с
            ev['recovery_push_rate'] = ev_push['recovery_rate']
            ev['push_episodes'] = ev_push['n_pushes']
            evlog.append(dict(step=gstep, **ev))
            json.dump(evlog, open(os.path.join(BC, args.prefix + '_slices.json'), 'w'), indent=1)
            # --- GIF best + med на каждом eval
            if recs:
                import make_v2_gif as G
                order = sorted(range(len(recs)), key=lambda i: recs[i]['vfwd'])
                for which, i in (('med', order[len(order) // 2]), ('best', order[-1])):
                    tag = '%s_%dk_%s' % (args.prefix, gstep // 1000, which)
                    try:
                        G.export_gif(tag, os.path.basename(args.out), gstep, recs[i], i, caption='step %dk %s' % (gstep // 1000, which))
                    except Exception as e:
                        print('  gif err', e)
            print('  EVAL@%d surv %.2f vfwd %.3f disp %.2f honest %.2f tilt %.1f/%.1f alt_f %.1f lift %.3f slide %.3f frozen %.2f timing %.2f (mov %.2f) recovery %.2f | kl %.4f' % (
                gstep, ev['surv_mean'], ev['vfwd_heading'], ev['disp_mean'], ev['disp_honest_mean'], ev['tilt_mean'], ev['tilt_max'],
                ev['alt_filt_mean'], ev['foot_lift_max'], ev['slide_mean'], ev['frozen_frac'], ev['timing_ok'],
                ev['timing_ok_moving'], ev['recovery_rate'], mkl), flush=True)
    print('done')


if __name__ == '__main__':
    main()
