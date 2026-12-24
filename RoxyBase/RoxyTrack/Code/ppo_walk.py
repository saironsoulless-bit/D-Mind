"""ppo_ramp.py — ramp tracking от zero-init политики + L2-якорь к rest.

Ключевые решения (по приказу):
 - актор = zero-init выходной слой (ctrl=0 == rest pose; держит 5.00 с / reward 1.598)
 - L2-якорь: r_anchor = -w_anchor * ||a||^2, w_anchor 0.10 → 0.05 → 0.02 → 0
 - ramp: 0-100k pose 0.2 anchor 0.10 | 100-200k pose 0.4 anchor 0.05 root/vel/ee/com 0.1
         200-400k pose 0.65 anchor 0.02 contact .25 flight -.20 root/vel/ee/com 0.15
         400k+ полные веса, anchor 0
 - рефлексы 0.30x, lr 1e-4 + adaptive KL, epochs 2, early-stop по KL после минибатча, NaN-guards
 - eval каждые 100k × 25 эпизодов (детерминированно, mean), metrics: survival, MPJPE, flight%, ncon
"""
import argparse, csv, json, os, sys, time
import numpy as np
import torch
import torch.nn as nn

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from track_env import RoxyTrackEnv, bad_clip_ids  # noqa: E402
from roxy_model import NAMES  # noqa: E402
import reward_dm as RDM  # noqa: E402
from bc_train_fast import Policy  # noqa: E402
from ppo_track2 import Critic, torso_up_y, ET_IDX, EE_IDX  # noqa: E402

ROOT = os.path.dirname(HERE)
V4 = os.path.join(ROOT, "Data", "dataset_v4")
BC = os.path.join(ROOT, "Data", "bc")
STAND = os.path.join(BC, "stand_clip.npz")
EXCL = {"100STYLE"}
ET_LINK, ET_TILT, ET_H = 0.5, 0.80, 0.60


def schedule(step):
    """ЛИНЕЙНЫЙ ramp по шагам рана: pose 0.2->0.4 за 200k, 0.4->0.65 за 200k;
    anchor 0.10->0.05 за 200k, 0.05->0.02 за 200k, 0.02->0 за 400k;
    contact/flight/cp — только после 400k."""
    def lerp(a, b, t):
        t = max(0.0, min(1.0, t))
        return a + (b - a) * t
    if step < 200000:
        t = step / 200000.0
        pose = lerp(0.2, 0.4, t); anchor = lerp(0.10, 0.05, t)
        root = vel = ee = com = 0.0
    elif step < 400000:
        t = (step - 200000) / 200000.0
        pose = lerp(0.4, 0.65, t); anchor = lerp(0.05, 0.02, t)
        root = vel = ee = com = 0.10
    else:
        t = (step - 400000) / 400000.0
        pose = 0.65; anchor = lerp(0.02, 0.0, t)
        root = vel = ee = com = 0.15
    contact = 0.25 if step >= 400000 else 0.0
    flight = 0.20 if step >= 400000 else 0.0
    cp = 0.08 if step >= 400000 else 0.0
    if step < 200000:
        root = vel = ee = com = 0.0
    elif step < 400000:
        root = vel = ee = com = 0.10
    return dict(pose=pose, anchor=anchor, contact=contact, flight=flight, root=root, vel=vel, ee=ee, com=com, cp=cp)


class Roll:
    def __init__(self, env, rows, rng, push=6.0, max_steps=150):
        self.env = env; self.rows = rows; self.rng = rng
        self.push = push; self.max_steps = max_steps
        self.w = schedule(0)
        self.ep_lens = []; self.nc_p = []; self.nc_r = []; self._wt_list = []
        self.adaptive = False; self.tau = 0.10; self.w_min = 0.25; self.w_max = 0.65
        self.w_prog = 0.0
        # anchor (b): отклонение qpos от rest (qpos0), нормированное на полуширину лимитов
        self.q_rest = env.m.qpos0[env.qadr].copy()
        self.q_rest_work = np.load(os.path.join(BC, "q_rest_work.npy"))
        self.half_range = np.maximum((env.hi - env.lo) / 2.0, 1e-6)
        self.anchor_form = "work"   # "work" = рабочая стойка (idle A073 f0); "rest" = qpos0 (старое); "action" = a^2
        # маска групп суставов для наблюдения за anchor (не меняет reward)
        self._jnames = [j["name"] for j in env.r.joints]
        def _gid(n):
            nl = n.lower()
            if any(k in nl for k in ("leg", "knee", "foot", "toe")): return "legs"
            if any(k in nl for k in ("spine", "chest", "neck", "head")): return "torso"
            return "arms"
        self._grp = [ _gid(n) for n in self._jnames ]
        self.contrib = {"alive": [], "prog": [], "pose": [], "anchor": [], "contact": [], "other": []}
        self.gr_anchor = {"legs": [], "torso": [], "arms": []}
        self.ep_contrib = {"alive": 0.0, "prog": 0.0, "pose": 0.0, "anchor": 0.0, "contact": 0.0, "other": 0.0, "steps": 0}

    def start(self):
        env = self.env
        r = self.rows[int(self.rng.integers(0, len(self.rows)))]
        env._cache.clear(); env.set_clip(r["npz"])
        env.reset(frame=int(self.rng.integers(0, max(1, env.T - 2))))
        self.steps = 0; self.prev_a = None; self.obs = env.obs()
        self._prev_com = env.d.subtree_com[1].copy()
        _f0 = int(env.frame)
        self._d_prev = float(np.linalg.norm(env.d.qpos[[0, 2]] - env.Q[min(_f0, env.T - 1)][[0, 2]]))
        self.ep_contrib = {"alive": 0.0, "prog": 0.0, "pose": 0.0, "anchor": 0.0, "contact": 0.0, "other": 0.0, "steps": 0}
        return self.obs

    def step(self, a):
        env = self.env
        if self.rng.random() < 0.03:
            j = self.rng.uniform(-1, 1, 2) * self.push
            env.d.qvel[0] += j[0] / 96.74; env.d.qvel[2] += j[1] / 96.74
        prev = self.prev_a if self.prev_a is not None else np.zeros(48)
        env.step(a); self.steps += 1
        t = min(env.frame, env.T - 1)
        pos, quat, tilt, fy = env.model_state()
        rpos, rquat, rtilt, rfy = env.ref_state(t)
        rp1, rv1, rq1 = env._ref_root(t)
        mv = np.concatenate([env.d.qvel[0:3], env.d.qvel[3:6]])
        t2 = min(t + 1, env.T - 1); t1 = max(t - 1, 0); dtt = max((t2 - t1) / 30.0, 1e-6)
        rv = np.zeros(6); rv[0:3] = (env.Q[t2][0:3] - env.Q[t1][0:3]) / dtt
        ee_err = np.asarray(pos)[EE_IDX] - np.asarray(rpos)[EE_IDX]
        com = env.d.subtree_com[1]; rcom = rpos.mean(0)
        com_rel = (com - env.d.qpos[0:3]) - (rcom - rp1)
        jv_err = env.d.qvel[env.dadr] - ((env.A[min(t + 1, env.T - 1)] - env.A[max(t - 1, 0)]) / (2 / 30.0))
        _com = com
        _vcom = (_com - self._prev_com) * 30.0
        self._prev_com = _com.copy()
        _w0 = float(np.sqrt(9.81 / max(float(_com[1]), 0.2)))
        _xi = _com + _vcom / _w0
        _xi_ref = np.asarray(rcom) + np.asarray(rv[0:3]) / _w0
        nc_p = env.policy_ncon(); nc_r = env.ref_ncon(t)
        self.nc_p.append(nc_p); self.nc_r.append(nc_r)
        c = RDM.components(pos, rpos, quat, rquat, tilt,
                           np.array([fy[0] - rfy[0], fy[1] - rfy[1]]), a, prev,
                           root_vel=mv, ref_root_vel=rv, alive=float(env.d.qpos[1]) >= 0.30,
                           root_pos=env.d.qpos[0:3], ref_root_pos=rp1, ee_err=ee_err,
                           com_err=com_rel, joint_vel_err=jv_err, lam_reg=1.0,
                           cp_err=(_xi - _xi_ref)[[0, 2]],
                           ncon_err=float(nc_p - nc_r), ncon_pol=nc_p, ncon_ref=nc_r)
        w = self.w
        if getattr(self, "adaptive", False):
            _mg = env.ref_margin(t)
            _tau = self.tau; _wmin = self.w_min; _wmax = self.w_max
            _f = float(np.clip((_mg + _tau) / _tau, 0.0, 1.0))     # 0 при margin<=-tau, 1 при margin>=0
            _wt = _wmin + (_wmax - _wmin) * _f
        else:
            _wt = w["pose"]
        self._wt_list.append(float(_wt))
        _pose_t = _wt * c["r_pose"]; _alive_t = RDM.W_ALIVE * c["r_alive"]
        if self.anchor_form in ("rest", "work"):
            _qref = self.q_rest_work if self.anchor_form == "work" else self.q_rest
            _aq = (env.d.qpos[env.qadr] - _qref) / self.half_range
            _anchor_t = -w["anchor"] * float(np.mean(_aq ** 2))
            # наблюдение: вклад anchor по группам суставов (legs / torso / arms)
            _sq = _aq ** 2
            _ga = {"legs": 0.0, "torso": 0.0, "arms": 0.0}
            for _i, _g in enumerate(self._grp):
                _ga[_g] += float(_sq[_i])
            self.gr_anchor.setdefault("legs", []).append(-w["anchor"] * _ga["legs"] / len(_sq))
            self.gr_anchor.setdefault("torso", []).append(-w["anchor"] * _ga["torso"] / len(_sq))
            self.gr_anchor.setdefault("arms", []).append(-w["anchor"] * _ga["arms"] / len(_sq))
        else:
            _anchor_t = -w["anchor"] * float(np.mean(np.asarray(a) ** 2))
        _contact_t = w["contact"] * c["r_contact"] - w["flight"] * c["flight_pen"]
        rew = (_pose_t + w["vel"] * c["r_v"] + w["ee"] * c["r_ee"] + w["com"] * c["r_com"]
               + w["root"] * (c["r_root_pos"] + c["r_root_vel"]) + w["cp"] * c["r_cp"]
               + _contact_t + _alive_t + RDM.W_TILT * c["r_tilt"] + RDM.W_FOOT * c["r_foot"]
               - RDM.W_JERK * c["r_jerk"] + _anchor_t)
        # ---- potential-based shaping: root-progress F = w_prog*(d_t - d_{t+1}), d = ||r_pol(x,z) - r_ref(x,z)||
        _d_now = float(np.linalg.norm(env.d.qpos[[0, 2]] - env.Q[t][[0, 2]]))
        _F = float(self.w_prog) * (float(self._d_prev) - _d_now) if self.w_prog > 0 else 0.0
        self._d_prev = _d_now
        rew += _F
        self.contrib["alive"].append(_alive_t); self.contrib["prog"].append(_F); self.contrib["pose"].append(_pose_t)
        self.contrib["anchor"].append(_anchor_t); self.contrib["contact"].append(_contact_t)
        self.contrib["other"].append(rew - _alive_t - _F - _pose_t - _anchor_t - _contact_t)
        _ec = self.ep_contrib
        _ec["alive"] += _alive_t; _ec["prog"] += _F; _ec["pose"] += _pose_t; _ec["anchor"] += _anchor_t
        _ec["contact"] += _contact_t; _ec["other"] += (rew - _alive_t - _F - _pose_t - _anchor_t - _contact_t); _ec["steps"] += 1
        # ET: только падение/наклон/высота (link-distance не режем — трекинг ещё слабый)
        term = (float(env.d.qpos[1]) < ET_H) or (torso_up_y(quat) < ET_TILT) or (c["e_pos"] > 0.8)
        trunc = (not term) and (env.frame >= env.T - 1 or self.steps >= self.max_steps)
        self.prev_a = np.asarray(a, float).copy()
        self.obs = env.obs()
        return self.obs, float(rew), term, trunc, c, nc_p, nc_r


def evaluate(env, actor, rows, n_ep=25, seconds=5.0):
    out = {}
    rng = np.random.default_rng(11)
    targets = [("STAND", None)] + [(p.split("/")[-1][:16], p) for p in
                                   ("LAFAN1/walk1_subject1", "CMU_MoCap/002/02_01",
                                    "BandaiNamco/Bandai-Namco-Research-Motiondataset-1/data/dataset-1_walk_normal_001")]
    for name, pref in targets:
        if pref is None:
            npz = STAND; T = 150
        else:
            cand = [r for r in rows if r["clip_id"].startswith(pref)]
            if not cand: continue
            npz = cand[0]["npz"]
            env._cache.clear(); env.set_clip(npz); T = env.T
        env._cache.clear(); env.set_clip(npz)
        sv = []; mp = []; fl = []
        for e in range(n_ep):
            env.reset(frame=0 if pref is None else int(rng.integers(0, max(1, T - 2))))
            cp = []; cr = []; mm = []
            for k in range(int(seconds * 30)):
                with torch.no_grad():
                    a = actor(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
                env.step(np.clip(a, env.lo, env.hi))
                t = min(env.frame, env.T - 1)
                pos, quat, _, _ = env.model_state(); rpos, _, _, _ = env.ref_state(t)
                mm.append(float(np.linalg.norm(pos - rpos, axis=1).mean()))
                cp.append(env.policy_ncon()); cr.append(env.ref_ncon(t))
                if env.d.qpos[1] < ET_H or torso_up_y(quat) < ET_TILT: break
            cp = np.array(cp); cr = np.array(cr)
            sv.append(len(mm) / 30.0); mp.append(float(np.mean(mm)))
            fl.append(float(np.mean((cp == 0) & (cr > 0))))
        out[name] = {"surv_mean": float(np.mean(sv)), "surv_std": float(np.std(sv)),
                     "mpjpe": float(np.mean(mp)), "flight": float(np.mean(fl))}
    return out


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--steps", type=int, default=1000000)
    ap.add_argument("--rollout", type=int, default=2048)
    ap.add_argument("--epochs", type=int, default=2)
    ap.add_argument("--minibatch", type=int, default=256)
    ap.add_argument("--lr", type=float, default=1e-4)
    ap.add_argument("--lr_floor", type=float, default=3e-5)
    ap.add_argument("--lr_max", type=float, default=1e-4)
    ap.add_argument("--ent", type=float, default=0.005)
    ap.add_argument("--w_prog", type=float, default=0.0)   # potential-based root-progress shaping
    ap.add_argument("--anchor_w", type=float, default=0.02)   # вес anchor (для fixed_weights)
    ap.add_argument("--anchor_form", type=str, default="work")   # "work" = рабочая стойка; "rest" = qpos0; "action" = a^2
    ap.add_argument("--kl_target", type=float, default=-1.0)   # <0 = авто от sigma
    ap.add_argument("--sigma", type=float, default=0.03)
    ap.add_argument("--eval_ep", type=int, default=50)
    ap.add_argument("--reflex_scale", type=float, default=0.3)
    ap.add_argument("--adaptive", type=int, default=1)
    ap.add_argument("--fixed_weights", type=int, default=1)   # 1 = финальные веса сразу (ramp пройден)
    ap.add_argument("--tau", type=float, default=0.10)
    ap.add_argument("--w_min", type=float, default=0.25)
    ap.add_argument("--w_max", type=float, default=0.65)
    ap.add_argument("--seed", type=int, default=0)
    ap.add_argument("--resume", default="")
    ap.add_argument("--out", default=os.path.join(BC, "ppo_ramp.pt"))
    args = ap.parse_args()
    if args.kl_target is None or args.kl_target < 0:
        # KL ≈ (Δμ/σ)²/2; при σ=0.03 и Δμ=0.4σ → 0.08
        args.kl_target = 0.08 * (args.sigma / 0.03) ** 2
    print("kl_target = %.3f (sigma %.3f)" % (args.kl_target, args.sigma), flush=True)
    torch.manual_seed(args.seed); np.random.seed(args.seed)
    rng = np.random.default_rng(args.seed)

    env = RoxyTrackEnv()
    if args.reflex_scale > 0:
        r = env.ensure_reflex(True, True)
        r.spring *= args.reflex_scale; r.damper *= args.reflex_scale; r.vest_k *= args.reflex_scale
    bad = bad_clip_ids()
    _cand = json.load(open(os.path.join(BC, "stable_candidates_v2.json"), encoding="utf-8"))
    _sel_ids = {c["clip_id"] for c in _cand["selected_clips"]}
    rows = [r for r in csv.DictReader(open(os.path.join(V4, "dataset_manifest.csv"), encoding="utf-8"))
            if r["clip_id"] in _sel_ids and r["clip_id"] not in bad]
    print("TARGET: %d candidates (walking stable set)" % len(rows), flush=True)

    obs_dim = env.obs_dim; act_dim = env.nu
    actor = Policy(obs_dim, act_dim, 256)
    with torch.no_grad():
        actor.mean.zero_(); actor.std.fill_(1.0)
        actor.net[-1].weight.zero_(); actor.net[-1].bias.zero_()   # выход = 0 == rest pose
    start_iter = 0
    if args.resume:
        ck = torch.load(args.resume, weights_only=False)
        actor.load_state_dict({k: v for k, v in ck["state_dict"].items()}, strict=False)
        start_iter = int(ck.get("global_step", 0)) // args.rollout
        print("resume", args.resume, "step", start_iter * args.rollout, flush=True)
        _ck_critic = ck.get("critic")
    actor.log_std = nn.Parameter(torch.full((act_dim,), float(np.log(args.sigma))))
    critic = Critic(obs_dim)
    if args.resume and _ck_critic is not None:
        try:
            critic.load_state_dict(_ck_critic); print("resume: critic restored", flush=True)
        except Exception as e:
            print("resume: critic load failed", e, flush=True)
    opt = torch.optim.Adam(list(actor.parameters()) + list(critic.parameters()), lr=args.lr)

    roll = Roll(env, rows, rng)
    roll.adaptive = False
    roll.anchor_form = args.anchor_form
    print("anchor form=%s weight=%.3f" % (roll.anchor_form, args.anchor_w), flush=True)
    roll.tau = args.tau; roll.w_min = args.w_min; roll.w_max = args.w_max
    roll.w_prog = float(args.w_prog)
    print("root-progress shaping w_prog = %.2f" % roll.w_prog, flush=True)
    roll.start()
    n_iter = args.steps // args.rollout
    logs = []; evlog = []
    t0 = time.time()
    _last_warm = -1
    _vwarm = 0
    for it in range(n_iter):
        gstep = (start_iter + it + 1) * args.rollout
        rel = gstep - start_iter * args.rollout
        # ВЕРСИЯ C, ФИКСИРОВАННАЯ — единственное изменение относительно прошлых ранов: таргет
        roll.w = dict(pose=0.65, anchor=float(args.anchor_w), contact=0.25, flight=0.20, root=0.15, vel=0.10,
                      ee=0.15, com=0.10, cp=0.08)
        # value warmup каждые 10k шагов (1 итерация actor lr=0)
        _wb = rel // 10000
        do_vwarm = (_wb != _last_warm) and rel > 0
        if do_vwarm: _last_warm = _wb
        OB = []; AC = []; LP = []; RW = []; TERM = []; TRUNC = []; VA = []
        ep_contrib_log = []
        for st in range(args.rollout):
            ob = torch.as_tensor(roll.obs[None], dtype=torch.float32)
            with torch.no_grad():
                mu = actor(ob); sd = actor.log_std.exp()
                dist = torch.distributions.Normal(mu, sd)
                a = dist.sample(); v = critic(ob)
            a_np = np.clip(a.numpy()[0], env.lo, env.hi)
            with torch.no_grad():
                lp = torch.distributions.Normal(mu, sd).log_prob(
                    torch.as_tensor(a_np[None], dtype=torch.float32)).sum(-1)
            nobs, rew, term, trunc, comps, nc_p, nc_r = roll.step(a_np)
            OB.append(ob.numpy()[0]); AC.append(a_np.copy()); LP.append(float(lp)); RW.append(rew)
            TERM.append(term); TRUNC.append(trunc); VA.append(float(v))
            if term or trunc:
                roll.ep_lens.append(roll.steps)
                _e = roll.ep_contrib
                ep_contrib_log.append(_e)
                roll.start()
        with torch.no_grad():
            last_v = float(critic(torch.as_tensor(roll.obs[None], dtype=torch.float32)))
        OB = np.asarray(OB, np.float32); AC = np.asarray(AC, np.float32)
        LP = np.asarray(LP); RW = np.asarray(RW); TERM = np.asarray(TERM); VA = np.asarray(VA)
        # running-нормализация reward
        if not hasattr(main, "_rs") or main._rs is None:
            main._rs = {"m": float(RW.mean()), "v": float(RW.std()) + 1e-6, "n": args.rollout}
        rs = main._rs
        d = RW.mean() - rs["m"]; rs["n"] += len(RW)
        rs["m"] += d / rs["n"] * len(RW)
        rs["v"] = np.sqrt(0.99 * rs["v"] ** 2 + 0.01 * RW.var() + 1e-9)
        RWn = RW / (rs["v"] + 1e-6)
        adv = np.zeros(args.rollout); gae = 0.0
        for i in reversed(range(args.rollout)):
            nv = last_v if i == args.rollout - 1 else VA[i + 1]
            if TERM[i]: nv = 0.0
            delta = RWn[i] + 0.99 * nv - VA[i]
            gae = delta + 0.99 * 0.95 * (0.0 if TERM[i] else gae)
            adv[i] = gae
        adv = (adv - adv.mean()) / (adv.std() + 1e-8)
        ret = adv + VA
        idx = np.arange(args.rollout); _kls = []
        for ep in range(args.epochs):
            rng.shuffle(idx)
            for s in range(0, args.rollout, args.minibatch):
                mb = idx[s:s + args.minibatch]
                ob = torch.from_numpy(OB[mb]); ac = torch.from_numpy(AC[mb]); old = torch.from_numpy(LP[mb])
                advb = torch.from_numpy(adv[mb]); retb = torch.from_numpy(ret[mb])
                mu = actor(ob)
                if not torch.isfinite(mu).all():
                    opt.zero_grad(); continue
                dist = torch.distributions.Normal(mu, actor.log_std.exp())
                nl = dist.log_prob(ac).sum(-1); logr = nl - old; ratio = logr.exp()
                with torch.no_grad():
                    kl = float(((ratio - 1) - logr).mean())
                    if not np.isfinite(kl): kl = 0.0
                s1 = ratio * advb; s2 = torch.clamp(ratio, 0.8, 1.2) * advb
                pi = -torch.min(s1, s2).mean(); v = critic(ob); vl = ((v - retb) ** 2).mean()
                loss = pi + 0.5 * vl - args.ent * dist.entropy().sum(-1).mean()
                if not torch.isfinite(loss):
                    opt.zero_grad(); continue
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
                if kl > 1.5 * args.kl_target:      # СРАЗУ break, не по среднему
                    break
            if len(_kls) and _kls[-1] > 1.5 * args.kl_target:
                break
        if do_vwarm:
            # НАСТОЯЩИЙ value warmup: 40 шагов только по критику (актор не трогаем)
            vopt = torch.optim.Adam(critic.parameters(), lr=1e-3)
            for _ in range(40):
                mb = rng.integers(0, len(OB), 256)
                vq = critic(torch.from_numpy(OB[mb]))
                vlq = ((vq - torch.from_numpy(ret[mb])) ** 2).mean()
                if not torch.isfinite(vlq):
                    break
                vopt.zero_grad(); vlq.backward(); vopt.step()
            _vwarm += 1
        mkl = float(np.mean(_kls)) if _kls else 0.0
        if mkl > 2.0 * args.kl_target: args.lr = max(args.lr_floor, args.lr * 0.7)
        elif mkl < 0.5 * args.kl_target: args.lr = min(args.lr_max, args.lr * 1.15)
        for g in opt.param_groups: g["lr"] = args.lr
        rec = {"it": it, "step": gstep, "rew": float(RW.mean()), "kl": mkl, "lr": args.lr,
               "surv_s": float(np.mean(roll.ep_lens[-20:])) / 30.0 if roll.ep_lens else None,
               "ncon_pol": float(np.mean(roll.nc_p)) if roll.nc_p else None,
               "ncon_ref": float(np.mean(roll.nc_r)) if roll.nc_r else None,
               "flight": float(np.mean(np.array(roll.nc_p) == 0)) if roll.nc_p else None,
               "w": roll.w, "vwarm": do_vwarm,
               "rs_mean": float(rs["m"]), "rs_std": float(rs["v"]),
               "w_track_mean": float(roll._wt_mean) if hasattr(roll, "_wt_mean") else None,
               # вклады за эпизод (среднее по завершившимся эпизодам окна) и на шаг
               "ep_alive": float(np.mean([e["alive"] for e in ep_contrib_log])) if ep_contrib_log else None,
               "ep_prog": float(np.mean([e["prog"] for e in ep_contrib_log])) if ep_contrib_log else None,
               "ep_pose": float(np.mean([e["pose"] for e in ep_contrib_log])) if ep_contrib_log else None,
               "ep_anchor": float(np.mean([e["anchor"] for e in ep_contrib_log])) if ep_contrib_log else None,
               "ep_contact": float(np.mean([e["contact"] for e in ep_contrib_log])) if ep_contrib_log else None,
               "ep_other": float(np.mean([e["other"] for e in ep_contrib_log])) if ep_contrib_log else None,
               "gr_anchor_legs": float(np.mean(roll.gr_anchor["legs"][-2048:])) if roll.gr_anchor["legs"] else None,
               "gr_anchor_torso": float(np.mean(roll.gr_anchor["torso"][-2048:])) if roll.gr_anchor["torso"] else None,
               "gr_anchor_arms": float(np.mean(roll.gr_anchor["arms"][-2048:])) if roll.gr_anchor["arms"] else None,
               "ep_steps": float(np.mean([e["steps"] for e in ep_contrib_log])) if ep_contrib_log else None,
               "step_alive": float(np.mean(roll.contrib["alive"][-2048:])) if roll.contrib["alive"] else None,
               "step_prog": float(np.mean(roll.contrib["prog"][-2048:])) if roll.contrib["prog"] else None,
               "step_pose": float(np.mean(roll.contrib["pose"][-2048:])) if roll.contrib["pose"] else None}
        logs.append(rec)
        roll._wt_mean = float(np.mean(roll._wt_list)) if roll._wt_list else None
        roll._wt_list.clear()
        if it % 5 == 0:
            print("it %3d step %7d rew %.3f kl %.4f lr %.1e surv %.2f s | ncon %.2f/%.2f flight %.0f%% | w_track %.2f anchor %.2f contact %.2f t %.0fs" % (
                it, gstep, rec["rew"], mkl, args.lr, rec["surv_s"] or -1,
                rec["ncon_pol"] or -1, rec["ncon_ref"] or -1, 100 * (rec["flight"] or 0),
                (rec.get("w_track_mean") or 0), roll.w["anchor"], roll.w["contact"], time.time() - t0), flush=True)
        if it % 5 == 0:
            print("   per-ep: alive %+.2f  prog %+.2f  pose %+.2f  anchor %+.2f  contact %+.2f  other %+.2f  (steps %.0f)" % (
                rec["ep_alive"] or 0, rec["ep_prog"] or 0, rec["ep_pose"] or 0, rec["ep_anchor"] or 0,
                rec["ep_contact"] or 0, rec["ep_other"] or 0, rec["ep_steps"] or 0), flush=True)
        if it % 5 == 0 and False:
            print("old it %3d step %7d rew %.3f kl %.4f lr %.1e surv %.2f s | ncon %.2f/%.2f flight %.0f%% | pose %.2f anchor %.2f contact %.2f t %.0fs" % (
                it, gstep, rec["rew"], mkl, args.lr, rec["surv_s"] or -1,
                rec["ncon_pol"] or -1, rec["ncon_ref"] or -1, 100 * (rec["flight"] or 0),
                roll.w["pose"], roll.w["anchor"], roll.w["contact"], time.time() - t0), flush=True)
        payload = {"state_dict": actor.state_dict(), "critic": critic.state_dict(), "obs_dim": obs_dim,
                   "act_dim": act_dim, "hidden": 256, "log_std": actor.log_std.detach().numpy().tolist(),
                   "iter": start_iter + it + 1, "global_step": gstep,
                   "note": "ppo_walk: reward C fixed + anchor work (q_rest_work) + shaping .30"}
        torch.save(payload, args.out)
        if gstep % 100000 < args.rollout:
            torch.save(payload, args.out.replace(".pt", "_ck%dk.pt" % (gstep // 1000)))
        if gstep % 100000 < args.rollout or (it == n_iter - 1):
            from eval_ramp import eval_set, eval_stand_work
            _cands = json.load(open(os.path.join(BC, "stable_candidates_v2.json"), encoding="utf-8"))["selected_clips"]
            ev = eval_set(env, actor, _cands, n_ep=50)
            st = eval_stand_work(env, actor, n_ep=50)
            evlog.append({"step": gstep, "walk": ev, "stand": st})
            json.dump(evlog, open(os.path.join(BC, "ppo_walk_slices.json"), "w"), indent=1)
            json.dump(logs, open(os.path.join(BC, "ppo_walk_log.json"), "w"), indent=1)
            print("  EVAL@%d  WALKING %.3f  surv %.2f±%.2f  MPJPE %.3f  flight %.3f  frozen %d  gait %.3f | STAND_work %.2f±%.2f dev %.4f" % (
                gstep, ev["summary"]["walking_survival"], ev["summary"]["surv_mean"], ev["summary"]["surv_std"],
                ev["summary"]["mpjpe_mean"], ev["summary"]["flight_mean"], ev["summary"]["frozen_episodes"],
                ev["summary"].get("gait_cycle_frac", -1), st["surv_mean"], st["surv_std"], st["dev_sq"]), flush=True)
    print("done")


if __name__ == "__main__":
    main()
