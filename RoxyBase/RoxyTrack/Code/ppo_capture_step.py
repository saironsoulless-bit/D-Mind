"""ppo_capture_step.py — этап 1: one-step capture (один шаг, поставленный в ξ).

Гипотеза (CAPTURE_POINT_XI.md): политике не хватает функционала захвата — награды за
ПРИЗЕМЛЕНИЕ стопы около capture point ξ = CoM + v_com/ω0. Прошлые раны платили за
single-support и высоту стопы, а не за место приземления.

Постановка:
  среда: stand_work_clip_15s (та же стойка), рефлексы .3×; старт — gate_policy.pt
  (BC+gate, лучше всех в замере: ξ в опоре .173, ошибка ξ→стопа .344 м).
  эпизод: 0.5 с стойка → РЫВОК (импульс J Н·с по случайному азимуту в конусе «вперёд»,
          т.е. в спину — ускоряет вперёд) → до 6 с на «поймать».
  награда (per step):
    r_alive .5, r_tilt −0.4·tilt/60°, r_step = exp(−|ξ−foot_center|²/2σ²) на ПРИЗЕМЛЕНИИ
    (σ=.07), r_xi_in = +.3 если ξ в опоре, −.3·(−margin)/.0925 если вне; r_slide −.8·max(0,slide−.1);
    r_alt = +.5 за смену single-support >5 кадров (шаг, не переступание); r_ds = −.4 (both ∧ vfwd>.1);
    r_ground = −.5 если обе стопы в контакте после толчка (нужно шагнуть, а не стоять).
    НЕТ r_gait за single-support и НЕТ r_lift за высоту.
  терминация: только реальное падение (h<.6 или torso_up_y<.8) — p=.3 при tilt>20 УБРАНА.
  PPO: rollout 2048, epochs 2, minibatch 256, lr 5e-5 (авто-KL .08), sigma .04, ent .005,
       GAE γ=.99 λ=.95, bootstrap на truncation (trunc — не терминация по падению).
  eval каждые 50k: 30 эп. детерминированно, метрики capture: успех (устоял 2 с после
       приземления), |ξ−стопа|, ξ_in после приземления, шаги (alt_filt), surv.
"""
import argparse, json, os, sys, time, math
import numpy as np
import torch
import torch.nn as nn
import mujoco

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
from track_env import RoxyTrackEnv
from bc_train_fast import Policy
from ppo_track2 import Critic, torso_up_y
from ppo_vel import foot_contacts, OBS_DIM
import diag_xi_capture as DX
from eval_ramp import load_policy

ROOT = os.path.dirname(HERE); BC = os.path.join(ROOT, 'Data', 'bc')
CLIP = os.path.join(BC, 'stand_work_clip_15s.npz')
ROWS = [{'clip_id': 'stand', 'npz': CLIP, 'dataset': 'SOMA'}]
MASS = 96.74
G = 9.81

ET_H = 0.6
TILT_FALL = 0.80           # torso_up_y < 0.80 = падение (как в eval_ramp)
EP_CAP = 180               # 6 с после старта (включая стойку 0.5 c)
T_PUSH = 15                # кадр толчка (0.5 с)
STEP_SIGMA = 0.15          # σ для r_step (м): при ошибке 0.33 м градиент ещё есть
W_ALIVE, W_TILT, W_STEP, W_XI, W_SLIDE, W_ALT, W_DS, W_GROUND = 0.5, 0.3, 2.0, 0.3, 0.8, 0.5, 0.4, 0.5
W_VEL = 0.0                # T2: вес цели по скорости (target .3) в дополнение к r_step
V_TARGET = 0.3
SIGMA_MAX = 0.012          # T1: потолок σ — чтобы PPO не уполз обратно к .04
SIGMA_MIN = 0.002
YAW0 = 0.0                 # stand-клип: курс ~0 (вперёд = +z), фиксируем для проекции скорости
VEL_SINGLE = 0             # T3b: 1 = r_vel только в single-support (скорость заработана шагом)
XI_SINGLE = 0              # T3c: 1 = r_xi (бонус ξ в опоре) только в single-support
ALIVE_BOTH_MULT = 1.0      # T3c: множитель alive в двойной опоре при движении (vproj>.05)
TILT_BOTH_W = 0.0          # T3c: прямой штраф за наклон при двух стопах (tilt>15)
XI_FRAC_OUT = 0.05         # малый штраф за ξ вне опоры (доля масштаба), чтобы награда за шаг была положительной
SLIDE_VTH = 0.1
XI_SIGMA_SCALE = 0.0925
PUSH_LO, PUSH_HI = 8.0, 30.0
PUSH_PROB = 1.0           # T3: доля эпизодов С толчком (1.0 = все; 0.5 = смесь)
PUSH_CONE = math.radians(45.0)    # азимут вокруг «вперёд» (в спину)


def _xi(env):
    """(xi(2), margin_xi, margin_com, pts) — как в diag_xi_capture (якобиан CoM)."""
    com, v, xi, w0 = DX.com_xi(env)
    pts = DX.support_pts(env)
    m = DX.margin(xi, pts)
    mc = DX.margin(com[[0, 2]], pts)
    return xi, (m if m is not None else -0.5), (mc if mc is not None else -0.5), pts


class CaptureRoll:
    def __init__(self, env, rng):
        self.env = env; self.rng = rng

    def reset(self):
        env = self.env
        env._cache.clear(); env.set_clip(CLIP); env.reset(frame=0)
        self.steps = 0; self.obs = env.obs().astype(np.float32)
        self.has_push = bool(self.rng.random() < PUSH_PROB)
        self.J = float(self.rng.uniform(PUSH_LO, PUSH_HI))
        self.az = float(self.rng.uniform(-PUSH_CONE, PUSH_CONE)) + np.pi / 2.0   # в спину (вперёд = +z у stand-клипа)
        self.pushed = False
        self.lc_p, self.rc_p = foot_contacts(env)
        self.last_single = None; self.seg_len = 0; self.alt = 0; self.last_seg = None
        self.n_land = 0; self.land_err = []; self.land_xi_in = 0
        self.xi_in_frames = 0; self.nsteps = 0
        self.push_tilt = 0.0
        self.landing_done = False
        self.land_t = None; self.alive_at_land = False; self.settle = 0
        return self.obs

    def _land_event(self, env, xi, pts):
        lc, rc = foot_contacts(env)
        err = None; side = None
        for sd, now, prev in (('Left', lc, self.lc_p), ('Right', rc, self.rc_p)):
            if now and not prev:
                fc = DX.foot_center(env, sd)
                err = float(np.linalg.norm(xi - fc)); side = sd
                fpts = DX.foot_pts_all(env, sd)
                mm = DX.margin(xi, fpts)
                self.land_xi_in += 1 if (mm or -1) > 0 else 0
        self.lc_p, self.rc_p = lc, rc
        return err, side

    def step(self, a):
        env = self.env
        if self.steps == T_PUSH and self.has_push:
            env.d.qvel[0] += self.J * math.cos(self.az) / MASS
            env.d.qvel[2] += self.J * math.sin(self.az) / MASS
            self.pushed = True
        env.step(np.clip(a, env.lo, env.hi)); self.steps += 1
        h = float(env.d.qpos[1])
        _, quat, tilt, _ = env.model_state()
        upy = torso_up_y(quat)
        xi, mxi, mcom, pts = _xi(env)
        lc, rc = foot_contacts(env)
        single = 'L' if (lc and not rc) else ('R' if (rc and not lc) else None)
        err, side = self._land_event(env, xi, pts)
        # alt (single-support >5 кадров, смена)
        if single is not None:
            if single == self.last_single: self.seg_len += 1
            else:
                if self.last_single is not None and self.seg_len > 5:
                    if self.last_seg is not None and self.last_seg != self.last_single: self.alt += 1
                    self.last_seg = self.last_single
                self.last_single = single; self.seg_len = 1
        else:
            if self.last_single is not None and self.seg_len > 5:
                if self.last_seg is not None and self.last_seg != self.last_single: self.alt += 1
                self.last_seg = self.last_single
            self.last_single = None; self.seg_len = 0
        r_step = 0.0
        if err is not None:                          # T3: приземления засчитываем ВСЕГДА (и в свободном ходе)
            self.n_land += 1; self.land_err.append(err)
            self.nsteps += 1
            r_step = float(np.exp(-(err ** 2) / (2 * STEP_SIGMA ** 2)))
            if self.land_t is None:
                self.land_t = self.steps; self.landing_done = True
        # ξ в опоре — бонус (без штрафа: после толчка награда должна оставаться положительной,
        # иначе агенту выгоднее упасть раньше; точность приземления задаёт r_step)
        # метрика xi-in-support считается ВСЕГДА (независимо от маски награды)
        if mxi is not None and mxi > 0:
            self.xi_in_frames += 1
        r_xi = 0.0
        if mxi is not None and (XI_SINGLE == 0 or single is not None):
            if mxi > 0: r_xi = 1.0
        # alive/up
        alive = 1.0 if (h >= ET_H and upy >= TILT_FALL) else 0.0
        r_tilt = -W_TILT * float(tilt) / 60.0
        # slide
        gpos = env.d.geom_xpos.copy()
        slide_v = 0.0
        if getattr(self, 'prev_gpos', None) is not None:
            fsL = fsR = 0.0
            for gi in env._sole:
                nm = env.m.geom(gi).name
                dv = np.hypot(gpos[gi][0] - self.prev_gpos[gi][0], gpos[gi][2] - self.prev_gpos[gi][2]) / env.dt_ctrl
                if 'Left' in nm: fsL = max(fsL, dv)
                else: fsR = max(fsR, dv)
            slide_v = max(fsL if lc else 0.0, fsR if rc else 0.0)
        self.prev_gpos = gpos
        r_slide = -max(0.0, slide_v - SLIDE_VTH)
        both = lc and rc
        # штраф за двойную опору — только ПОСЛЕ толчка и ДО первого приземления: нужно шагнуть, а не стоять.
        # после приземления двойная опора = восстановился, это хорошо.
        # T3: постоянный штраф за двойную опору ПРИ ДВИЖЕНИИ вперёд (наклон на двух стопах = не шаг).
        # Стоя( v≈0) не штрафуется. После толчка до приземления штраф тоже действует.
        _vproj = float(env.d.qvel[0]) * math.sin(YAW0) + float(env.d.qvel[2]) * math.cos(YAW0)
        r_ds = -1.0 if (both and _vproj > 0.1) else 0.0
        # T3c: урезаем alive в двойной опоре при движении (наклон/„едет на двух”); стояние не трогаем
        alive_eff = alive
        if ALIVE_BOTH_MULT < 1.0 and both and _vproj > 0.05:
            alive_eff = alive * ALIVE_BOTH_MULT
        r_lean = 0.0
        if TILT_BOTH_W > 0.0 and both and _vproj > 0.05 and float(tilt) > 15.0:
            r_lean = -min(1.0, (float(tilt) - 15.0) / 30.0)
        r_vel = 0.0
        if W_VEL > 0.0 and (VEL_SINGLE == 0 or single is not None):
            # T3b: скорость засчитывается ТОЛЬКО в single-support (шаг), не при наклоне на двух стопах
            vproj = float(env.d.qvel[0]) * math.sin(YAW0) + float(env.d.qvel[2]) * math.cos(YAW0)
            r_vel = float(np.clip(1.0 - abs(vproj - V_TARGET) / V_TARGET, 0.0, 1.0))
        rew = (W_ALIVE * alive_eff + W_STEP * r_step + W_XI * r_xi + W_SLIDE * r_slide
               + W_DS * r_ds + r_tilt + W_VEL * r_vel + TILT_BOTH_W * r_lean)
        if self.alt > getattr(self, '_alt_seen', 0):
            rew += W_ALT * (self.alt - self._alt_seen)
        self._alt_seen = self.alt
        # termination only by real fall
        term = bool(alive < 0.5)
        trunc = (not term) and (self.steps >= EP_CAP or env.frame >= env.T - 1)
        info = dict(h=h, tilt=float(tilt), upy=float(upy), xi=xi.tolist(), mxi=(mxi if mxi is not None else None),
                    mcom=(mcom if mcom is not None else None), err=err, side=side, alt=self.alt,
                    n_land=self.n_land, r_step=r_step, r_xi=r_xi, r_slide=r_slide, alive=alive,
                    term=term, pushed=self.pushed, lc=lc, rc=rc, slide_v=slide_v, r_vel=r_vel)
        self.obs = env.obs().astype(np.float32)
        return self.obs, float(rew), term, trunc, info


def make_actor(init_path, sigma):
    ck = torch.load(init_path, weights_only=False)
    actor = Policy(OBS_DIM, 48, 256)
    actor.load_state_dict({k: v for k, v in ck['state_dict'].items() if not k.startswith('log_std')}, strict=False)
    actor.log_std = nn.Parameter(torch.full((48,), float(np.log(sigma))))
    return actor, ck


def eval_capture(env, actor, n_ep=30, seed=900):
    """30 детерминированных эпизодов: толчок → попытка поймать.
    метрики: survived_after_push (устоял 2 с после толчка), шаг (alt≥1), ξ-в-опоре после
    приземления, |ξ−стопа| на приземлении, landed (было ли приземление)."""
    global PUSH_PROB
    _pp = PUSH_PROB
    PUSH_PROB = 1.0
    env._cache.clear(); env.set_clip(CLIP)
    out = []
    for e in range(n_ep):
        roll = CaptureRoll(env, np.random.default_rng(seed + e))
        ob = roll.reset()
        # детерминированно, но толчок — свой J/az по rng (seed+e)
        n = 0; fell = False; land = False
        vv = []; p0 = env.d.qpos[[0, 2]].copy()
        for k in range(EP_CAP):
            with torch.no_grad():
                a = actor(torch.as_tensor(ob[None], dtype=torch.float32)).numpy()[0]
            ob, rew, term, trunc, info = roll.step(a); n += 1
            vv.append(float(env.d.qvel[0]) * math.sin(YAW0) + float(env.d.qvel[2]) * math.cos(YAW0))
            if info['term']:
                fell = True; break
            if trunc: break
        disp = float(np.linalg.norm(env.d.qpos[[0, 2]] - p0))
        vfwd = float(np.mean(vv[T_PUSH:])) if len(vv) > T_PUSH else 0.0
        # ИСПРАВЛЕНО (2026-12-29): «устоял 2 с после толчка» = дожил до T_PUSH+60 (75) кадров,
        # независимо от того, упал ли позже. Прежняя версия требовала (not fell), т.е. «дошёл до cap».
        surv2s = (n >= T_PUSH + 60)
        out.append(dict(ep=e, n=n, fell=fell, surv_after_push=bool(surv2s), surv2s=bool(surv2s),
                        reached_cap=bool(n >= EP_CAP), vfwd=round(vfwd, 3), disp=round(disp, 2),
                        alt=roll.alt, n_land=roll.n_land,
                        err=(float(np.mean(roll.land_err)) if roll.land_err else None),
                        xi_in_after=(roll.xi_in_frames / max(1, n - T_PUSH)),
                        J=roll.J, az=round(float(np.degrees(roll.az))),
                        landed=bool(roll.n_land >= 1)))
    ev = dict(n=len(out), push=round(float(np.mean([o['surv2s'] for o in out])), 3),
              reached_cap=round(float(np.mean([o['reached_cap'] for o in out])), 3),
              landed=round(float(np.mean([o['landed'] for o in out])), 3),
              alt_mean=round(float(np.mean([o['alt'] for o in out])), 2),
              err_mean=(round(float(np.mean([o['err'] for o in out if o['err'] is not None])), 3) if any(o['err'] is not None for o in out) else None),
              xi_in_after=round(float(np.mean([o['xi_in_after'] for o in out])), 3),
              n_mean=round(float(np.mean([o['n'] for o in out])), 1),
              vfwd=round(float(np.mean([o['vfwd'] for o in out])), 3),
              disp=round(float(np.mean([o['disp'] for o in out])), 2),
              fell=round(float(np.mean([o['fell'] for o in out])), 3))
    PUSH_PROB = _pp
    return ev, out


def main():
    global W_STEP, W_XI, W_ALT, STEP_SIGMA, PUSH_LO, PUSH_HI, W_DS, W_ALIVE, W_TILT
    ap = argparse.ArgumentParser()
    ap.add_argument('--steps', type=int, default=200000)
    ap.add_argument('--rollout', type=int, default=2048)
    ap.add_argument('--epochs', type=int, default=2)
    ap.add_argument('--minibatch', type=int, default=256)
    ap.add_argument('--lr', type=float, default=5e-5)
    ap.add_argument('--lr_floor', type=float, default=1e-7)
    ap.add_argument('--lr_max', type=float, default=5e-4)
    ap.add_argument('--ent', type=float, default=0.005)
    ap.add_argument('--sigma', type=float, default=0.04)
    ap.add_argument('--kl_target', type=float, default=0.08)
    ap.add_argument('--init', default=os.path.join(BC, 'ppo_vel_shape_2e_ck200k.pt'))
    ap.add_argument('--out', default=os.path.join(BC, 'ppo_capture_step.pt'))
    ap.add_argument('--prefix', default='ppo_capture_step')
    ap.add_argument('--seed', type=int, default=0)
    ap.add_argument('--eval_every', type=int, default=50000)
    ap.add_argument('--eval_ep', type=int, default=30)
    ap.add_argument('--push_lo', type=float, default=PUSH_LO)
    ap.add_argument('--push_hi', type=float, default=PUSH_HI)
    ap.add_argument('--w_step', type=float, default=W_STEP)
    ap.add_argument('--w_ds', type=float, default=W_DS)
    ap.add_argument('--w_alive', type=float, default=W_ALIVE)
    ap.add_argument('--w_tilt', type=float, default=W_TILT)
    ap.add_argument('--w_xi', type=float, default=W_XI)
    ap.add_argument('--w_alt', type=float, default=W_ALT)
    ap.add_argument('--step_sigma', type=float, default=STEP_SIGMA)
    ap.add_argument('--no_push', type=int, default=0)
    ap.add_argument('--push_prob', type=float, default=1.0)
    ap.add_argument('--vel_single', type=int, default=0)
    ap.add_argument('--xi_single', type=int, default=0)
    ap.add_argument('--alive_both_mult', type=float, default=1.0)
    ap.add_argument('--tilt_both_w', type=float, default=0.0)
    ap.add_argument('--w_vel', type=float, default=0.0)
    ap.add_argument('--v_target', type=float, default=0.3)
    ap.add_argument('--sigma_max', type=float, default=0.012)
    ap.add_argument('--sigma_min', type=float, default=0.002)
    args = ap.parse_args()
    global W_VEL, V_TARGET, SIGMA_MAX, SIGMA_MIN, PUSH_PROB, VEL_SINGLE, XI_SINGLE, ALIVE_BOTH_MULT, TILT_BOTH_W
    PUSH_PROB = args.push_prob
    VEL_SINGLE = args.vel_single
    XI_SINGLE = args.xi_single
    ALIVE_BOTH_MULT = args.alive_both_mult
    TILT_BOTH_W = args.tilt_both_w
    W_VEL, V_TARGET = args.w_vel, args.v_target
    SIGMA_MAX, SIGMA_MIN = args.sigma_max, args.sigma_min
    W_STEP, W_XI, W_ALT, STEP_SIGMA = args.w_step, args.w_xi, args.w_alt, args.step_sigma
    W_DS = args.w_ds
    W_ALIVE = args.w_alive
    W_TILT = args.w_tilt
    PUSH_LO, PUSH_HI = args.push_lo, args.push_hi
    torch.manual_seed(args.seed); np.random.seed(args.seed)
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    actor, ck = make_actor(args.init, args.sigma)
    critic = Critic(OBS_DIM)
    opt = torch.optim.Adam(list(actor.parameters()) + list(critic.parameters()), lr=args.lr)
    rng = np.random.default_rng(args.seed)
    roll = CaptureRoll(env, rng); roll.reset()
    t0 = time.time(); n_iter = args.steps // args.rollout
    logs = []; evlog = []
    print('CAPTURE-STEP: init %s | push %.0f-%.0f N.s cone 45deg | w_step %.1f sigma %.3f (cap %.3f) w_xi %.1f w_alt %.1f w_vel %.2f push_prob %.2f vel_single %d xi_single %d alive_both %.2f tilt_both_w %.1f w_alive %.2f | term fall only | steps %d' % (
        os.path.basename(args.init), PUSH_LO, PUSH_HI, W_STEP, args.sigma, args.sigma_max, W_XI, W_ALT, W_VEL, PUSH_PROB, args.vel_single, args.xi_single, args.alive_both_mult, args.tilt_both_w, W_ALIVE, args.steps), flush=True)
    for it in range(n_iter):
        gstep = (it + 1) * args.rollout
        OB = []; AC = []; LP = []; RW = []; TERM = []; TRUNC = []; VA = []; INF = []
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
            TERM.append(term); TRUNC.append(trunc); VA.append(float(v)); INF.append(info)
            if term or trunc: roll.reset()
        with torch.no_grad():
            last_v = float(critic(torch.as_tensor(roll.obs[None], dtype=torch.float32)))
        OB = np.asarray(OB, np.float32); AC = np.asarray(AC, np.float32)
        LP = np.asarray(LP); RW = np.asarray(RW); TERM = np.asarray(TERM); TRUNC = np.asarray(TRUNC); VA = np.asarray(VA)
        adv = np.zeros(args.rollout); gae = 0.0
        for i in reversed(range(args.rollout)):
            nv = last_v if i == args.rollout - 1 else VA[i + 1]
            # bootstrap на truncation (не терминация по падению)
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
        # T1: потолок σ — не даём PPO уползти обратно к .04 (навык при .04 стоит .17)
        with torch.no_grad():
            actor.log_std.data.clamp_(math.log(args.sigma_min), math.log(args.sigma_max))
        errs = [x['err'] for x in INF if x['err'] is not None]
        rec = dict(it=it, step=gstep, rew=float(RW.mean()), kl=mkl, lr=args.lr,
                   alive=float(np.mean([x['alive'] for x in INF])),
                   r_step=float(np.mean([x['r_step'] for x in INF])),
                   r_xi=float(np.mean([x['r_xi'] for x in INF])),
                   r_vel=float(np.mean([x.get('r_vel', 0.0) for x in INF])),
                   r_slide=float(np.mean([x['r_slide'] for x in INF])),
                   alt=float(np.mean([x['alt'] for x in INF])),
                   mxi=float(np.mean([x['mxi'] for x in INF if x['mxi'] is not None])) if any(x['mxi'] is not None for x in INF) else 0.0,
                   err=(float(np.mean(errs)) if errs else None),
                   n_land=(len(errs)))
        logs.append(rec)
        if it % 5 == 0:
            print('it %3d step %6d rew %.3f kl %.4f lr %.1e | alive %.2f r_step %.3f err %s r_xi %.3f alt %.2f | t %.0fs' % (
                it, gstep, rec['rew'], mkl, args.lr, rec['alive'], rec['r_step'],
                ('%.3f' % rec['err']) if rec['err'] is not None else '-', rec['r_xi'], rec['alt'],
                time.time() - t0), flush=True)
        payload = dict(state_dict=actor.state_dict(), critic=critic.state_dict(), obs_dim=OBS_DIM,
                       act_dim=48, hidden=256, log_std=actor.log_std.detach().numpy().tolist(),
                       iter=it + 1, global_step=gstep, sigma=args.sigma,
                       sigma_learned=float(actor.log_std.exp().mean()),
                       note=('capture-step T1/T2: sigma<=%.3f, w_vel %.2f, r_step at landing, xi-in-support, fall-only term' % (args.sigma_max, W_VEL)))
        torch.save(payload, args.out)
        if gstep % 50000 < args.rollout:
            torch.save(payload, args.out.replace('.pt', '_ck%dk.pt' % (gstep // 1000)))
        json.dump(logs, open(os.path.join(BC, args.prefix + '_log.json'), 'w'), indent=1)
        if gstep % args.eval_every < args.rollout or it == n_iter - 1:
            ev, eps = eval_capture(env, actor, args.eval_ep)
            evlog.append(dict(step=gstep, **ev))
            json.dump(evlog, open(os.path.join(BC, args.prefix + '_slices.json'), 'w'), indent=1)
            json.dump(eps, open(os.path.join(BC, args.prefix + '_eval_ep.json'), 'w'), indent=1)
            print('  EVAL@%d surv2s %.2f cap %.2f landed %.2f alt %.2f err %s xi_in %.2f vfwd %.3f disp %.2f fell %.2f sigma %.4f' % (
                gstep, ev['push'], ev['reached_cap'], ev['landed'], ev['alt_mean'],
                ('%.3f' % ev['err_mean']) if ev['err_mean'] is not None else '-',
                ev['xi_in_after'], ev.get('vfwd', 0.0), ev.get('disp', 0.0), ev['fell'], float(actor.log_std.exp().mean())), flush=True)
    print('done')


if __name__ == '__main__':
    main()
