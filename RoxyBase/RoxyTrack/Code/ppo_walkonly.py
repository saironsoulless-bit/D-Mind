"""ppo_walkonly.py — WALK-ONLY PPO (21 walk-клипов, БЕЗ idle), мировой CoM, init distill_policy.pt, anchor 0, sigma .025.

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
from world_com import support_margin, support_margins, R_COM_SCALE, MARGIN0  # noqa: E402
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
    def __init__(self, env, rows, rng, push=6.0, max_steps=150, p_idle=0.5, push_prob=0.03):
        self.env = env; self.rows = rows; self.rng = rng
        self.push = push; self.max_steps = max_steps
        self.p_idle = float(p_idle); self.push_prob = float(push_prob); self.cur_mode = "walk"
        self.anchor_idle_only = False
        self.idle_rows = [r for r in rows if r.get("mode") == "idle"]
        self.walk_rows = [r for r in rows if r.get("mode") != "idle"]
        self.com_scale = R_COM_SCALE
        self.w_lat = 0.0; self.w_yaw = 0.0   # lateral balance (added in ppo_lat run)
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
        self.contrib = {"alive": [], "prog": [], "pose": [], "anchor": [], "contact": [], "other": [], "com": [], "flight": [], "lat": [], "yaw": []}
        self.gr_anchor = {"legs": [], "torso": [], "arms": []}
        self.ep_contrib = {"alive": 0.0, "prog": 0.0, "pose": 0.0, "anchor": 0.0, "contact": 0.0, "other": 0.0, "steps": 0, "com": 0.0, "flight": 0.0, "lat": 0.0, "yaw": 0.0, "mode": "walk"}

    def start(self, mode=None):
        env = self.env
        # mode: "idle" / "walk" (контроллер композиции по шагам); None -> случайно по p_idle
        if mode is None:
            mode = "idle" if (self.idle_rows and self.rng.random() < self.p_idle) else "walk"
        if mode == "idle" and self.idle_rows:
            pool = self.idle_rows; self.cur_mode = "idle"
        else:
            pool = self.walk_rows if self.walk_rows else self.rows; self.cur_mode = "walk"
        r = pool[int(self.rng.integers(0, len(pool)))]
        env._cache.clear(); env.set_clip(r["npz"])
        env.reset(frame=int(self.rng.integers(0, max(1, env.T - 2))))
        self.steps = 0; self.prev_a = None; self.obs = env.obs()
        self._prev_com = env.d.subtree_com[1].copy()
        _f0 = int(env.frame)
        self._d_prev = float(np.linalg.norm(env.d.qpos[[0, 2]] - env.Q[min(_f0, env.T - 1)][[0, 2]]))
        self.ep_contrib = {"alive": 0.0, "prog": 0.0, "pose": 0.0, "anchor": 0.0, "contact": 0.0, "other": 0.0, "steps": 0, "com": 0.0, "flight": 0.0, "lat": 0.0, "yaw": 0.0, "mode": "walk"}
        self.ep_contrib["mode"] = self.cur_mode
        return self.obs

    def step(self, a):
        env = self.env
        if self.cur_mode == "idle" and self.rng.random() < self.push_prob:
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
        # МИРОВОЙ CoM: запас CoM до опорного полигона (ремонт слепого root-relative r_com)
        c["r_com"] = float(np.clip(support_margin(env) / self.com_scale, 0.0, 1.0))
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
        _anchor_on = (self.anchor_form in ("rest", "work")) and (not self.anchor_idle_only or self.cur_mode == "idle")
        if _anchor_on:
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
        elif self.anchor_form in ("rest", "work"):
            _anchor_t = 0.0   # mode-conditional: в walk-режиме anchor не применяется
        else:
            _anchor_t = -w["anchor"] * float(np.mean(np.asarray(a) ** 2))
        _com_t = w["com"] * c["r_com"]
        _contact_t = w["contact"] * c["r_contact"]
        _flight_t = -w["flight"] * c["flight_pen"]
        # ---- LATERAL BALANCE (приказ 12-25 23:40): латераль = ось x (up = y, forward = z)
        _lat_m, _fwd_m, _xi = support_margins(env)
        _lat_t = 0.0; _yaw_t = 0.0
        if self.w_lat > 0.0:
            if _lat_m is None:
                _lat_m = -0.5
            # буквальная формула приказа: -w * max(0, edge - CoM) в метрах
            _lat_pen = max(0.0, -float(_lat_m))
            _lat_t = -self.w_lat * _lat_pen
        if self.w_yaw > 0.0:
            _yaw_rate = float(env.d.qvel[4])                    # angular vel about up-axis y = yaw rate, rad/s
            _yaw_t = -self.w_yaw * (_yaw_rate / 0.5) ** 2
        rew = (_pose_t + w["vel"] * c["r_v"] + w["ee"] * c["r_ee"] + _com_t
               + w["root"] * (c["r_root_pos"] + c["r_root_vel"]) + w["cp"] * c["r_cp"]
               + _contact_t + _flight_t + _alive_t + RDM.W_TILT * c["r_tilt"] + RDM.W_FOOT * c["r_foot"]
               - RDM.W_JERK * c["r_jerk"] + _anchor_t + _lat_t + _yaw_t)
        # ---- potential-based shaping: root-progress F = w_prog*(d_t - d_{t+1}), d = ||r_pol(x,z) - r_ref(x,z)||
        _d_now = float(np.linalg.norm(env.d.qpos[[0, 2]] - env.Q[t][[0, 2]]))
        _F = float(self.w_prog) * (float(self._d_prev) - _d_now) if self.w_prog > 0 else 0.0
        self._d_prev = _d_now
        rew += _F
        self.contrib["alive"].append(_alive_t); self.contrib["prog"].append(_F); self.contrib["pose"].append(_pose_t)
        self.contrib["anchor"].append(_anchor_t); self.contrib["contact"].append(_contact_t)
        self.contrib["com"].append(_com_t); self.contrib["flight"].append(_flight_t)
        self.contrib["lat"].append(_lat_t); self.contrib["yaw"].append(_yaw_t)
        self.contrib["other"].append(rew - _alive_t - _F - _pose_t - _anchor_t - _contact_t - _flight_t - _com_t - _lat_t - _yaw_t)
        _ec = self.ep_contrib
        _ec["alive"] += _alive_t; _ec["prog"] += _F; _ec["pose"] += _pose_t; _ec["anchor"] += _anchor_t
        _ec["contact"] += _contact_t; _ec["other"] += (rew - _alive_t - _F - _pose_t - _anchor_t - _contact_t - _flight_t - _com_t - _lat_t - _yaw_t); _ec["steps"] += 1
        _ec["com"] += _com_t; _ec["flight"] += _flight_t; _ec["lat"] += _lat_t; _ec["yaw"] += _yaw_t; _ec["mode"] = self.cur_mode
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
    ap.add_argument("--steps", type=int, default=600000)
    ap.add_argument("--rollout", type=int, default=2048)
    ap.add_argument("--epochs", type=int, default=2)
    ap.add_argument("--minibatch", type=int, default=256)
    ap.add_argument("--lr", type=float, default=2e-5)
    ap.add_argument("--lr_floor", type=float, default=2e-5)
    ap.add_argument("--lr_max", type=float, default=1e-4)
    ap.add_argument("--ent", type=float, default=0.005)
    ap.add_argument("--w_prog", type=float, default=0.30)
    ap.add_argument("--anchor_w", type=float, default=0.5)
    ap.add_argument("--anchor_form", type=str, default="work")
    ap.add_argument("--kl_target", type=float, default=0.08)
    ap.add_argument("--sigma", type=float, default=0.025)
    ap.add_argument("--reflex_scale", type=float, default=0.3)
    ap.add_argument("--p_idle", type=float, default=0.5)      # доля idle-эпизодов (микс 1:1)
    ap.add_argument("--anchor_const", type=float, default=0.0)   # >=0: фиксированный вес anchor (без расписания)
    ap.add_argument("--anchor_idle_only", type=int, default=0)  # 1 = anchor_work только в idle-режиме (mode-conditional)
    ap.add_argument("--kl_auto_sigma", type=int, default=0)     # 1 = kl_target *= (sigma/0.03)^2 (авто-цель по sigma)
    ap.add_argument("--push", type=float, default=6.0)
    ap.add_argument("--push_prob", type=float, default=0.03)
    ap.add_argument("--seed", type=int, default=0)
    ap.add_argument("--resume", default="")
    ap.add_argument("--out", default=os.path.join(BC, "ppo_walkonly.pt"))
    ap.add_argument("--eval_ep", type=int, default=50)
    ap.add_argument("--no_ladder", type=int, default=0)
    ap.add_argument("--w_lat", type=float, default=0.0)      # lateral CoM margin penalty weight (normalized by MARGIN0)
    ap.add_argument("--w_yaw", type=float, default=0.0)      # yaw-rate penalty weight (normalized by (0.5 rad/s)^2)
    ap.add_argument("--com_walk", type=float, default=-1.0)  # walk-mode com weight override (default: w["com"])
    ap.add_argument("--eval_prefix", type=str, default="ppo_walkonly")  # prefix for slices/log json
    ap.add_argument("--speed_max", type=float, default=0.0)   # >0: curriculum slow-first — только клипы со speed_mean <= speed_max
    ap.add_argument("--speed_min", type=float, default=0.0)   # >0: только клипы со speed_mean >= speed_min
    args = ap.parse_args()
    torch.manual_seed(args.seed); np.random.seed(args.seed)
    rng = np.random.default_rng(args.seed)
    if args.kl_auto_sigma:
        # KL ~ (dmu/sigma)^2/2: целевая KL масштабируется квадратом сигмы (0.08 при sigma=0.03)
        args.kl_target = args.kl_target * (args.sigma / 0.03) ** 2
        print("auto-KL: kl_target = %.5f for sigma %.4f" % (args.kl_target, args.sigma), flush=True)
    env = RoxyTrackEnv()
    if args.reflex_scale > 0:
        r = env.ensure_reflex(True, True)
        r.spring *= args.reflex_scale; r.damper *= args.reflex_scale; r.vest_k *= args.reflex_scale
    cands = json.load(open(os.path.join(BC, "stable_candidates_v2.json"), encoding="utf-8"))["selected_clips"]
    man = list(csv.DictReader(open(os.path.join(V4, "dataset_manifest.csv"), encoding="utf-8")))
    idle_row = [x for x in man if x["clip_id"] == "SomaUniform/221125/neutral_idle_loop_001/A073"][0]
    if args.speed_max > 0 or args.speed_min > 0:
        cands = [c for c in cands if (args.speed_max <= 0 or c.get("speed_mean", 0) <= args.speed_max)
                 and (args.speed_min <= 0 or c.get("speed_mean", 0) >= args.speed_min)]
        print("CURRICULUM speed filter: %d clips (speed_max=%s speed_min=%s)" % (len(cands), args.speed_max, args.speed_min), flush=True)
    walk_rows = [{"clip_id": c["clip_id"], "npz": c["npz"], "dataset": c["dataset"], "mode": "walk"} for c in cands]
    idle_rows = []
    rows = walk_rows   # WALK-ONLY: idle не в миксе (idle держится distill-ом отдельно)
    print("TARGETS: idle 1 clip (%s, %s frames) + walk %d clips" % (idle_row["clip_id"], idle_row["out_frames"], len(walk_rows)), flush=True)

    obs_dim = env.obs_dim; act_dim = env.nu
    actor = Policy(obs_dim, act_dim, 256)
    with torch.no_grad():
        actor.mean.zero_(); actor.std.fill_(1.0)
    start_iter = 0
    if args.resume:
        ck = torch.load(args.resume, weights_only=False)
        actor.load_state_dict({k: v for k, v in ck["state_dict"].items() if k != "log_std"}, strict=False)
        # WARM START: это init, а не продолжение расписания — отсчёт шагов рана с 0
        start_iter = 0
        print("warm start (init weights)", args.resume, "internal step of ckpt:", int(ck.get("global_step", 0)), flush=True)
        _ck_critic = ck.get("critic")
    else:
        _ck_critic = None
    actor.log_std = nn.Parameter(torch.full((act_dim,), float(np.log(args.sigma))))
    critic = Critic(obs_dim)
    if _ck_critic is not None:
        try:
            critic.load_state_dict(_ck_critic); print("resume: critic restored", flush=True)
        except Exception as e:
            print("resume: critic load failed", e, flush=True)
    opt = torch.optim.Adam(list(actor.parameters()) + list(critic.parameters()), lr=args.lr)

    roll = Roll(env, rows, rng, push=args.push, p_idle=args.p_idle, push_prob=args.push_prob)
    roll.adaptive = False
    roll.anchor_form = args.anchor_form
    roll.w_prog = float(args.w_prog)
    roll.w_lat = float(args.w_lat); roll.w_yaw = float(args.w_yaw)
    roll.anchor_idle_only = bool(args.anchor_idle_only)
    print("anchor_idle_only=%s  sigma=%.4f  kl_target=%.5f" % (roll.anchor_idle_only, args.sigma, args.kl_target), flush=True)
    n_iter = args.steps // args.rollout
    p_idle = float(args.p_idle)
    mix = {"idle": 0, "walk": 0}      # счётчики ТЕКУЩЕГО rollout (квота по шагам внутри батча)
    def next_mode():
        return "walk"   # walk-only ран: idle в миксе нет
    roll.start(mode=next_mode())
    logs = []; evlog = []
    t0 = time.time(); _last_warm = -1; _vwarm = 0
    ladder = []
    import eval_idle as EID
    from eval_ramp import eval_set, eval_stand_work as eval_stand_work_nopush
    from balance_work import eval_stand_work as eval_stand_work_push

    def anchor_w_for(gstep):
        # anchor 0.5 -> 0.2 -> 0 по срезам: <200k 0.5, 200k..400k 0.2, >=400k 0
        if gstep >= 400000: return 0.0
        if gstep >= 200000: return 0.2
        return 0.5

    for it in range(n_iter):
        gstep = (start_iter + it + 1) * args.rollout
        rel = gstep - start_iter * args.rollout
        aw = float(args.anchor_const) if args.anchor_const >= 0 else anchor_w_for(gstep)
        roll.w = dict(pose=0.65, anchor=float(aw), contact=0.25, flight=0.20, root=0.15, vel=0.10,
                      ee=0.15, com=(float(args.com_walk) if args.com_walk >= 0 else 0.10), cp=0.08)
        roll.p_idle = float(p_idle)
        _wb = rel // 10000
        do_vwarm = (_wb != _last_warm) and rel > 0
        if do_vwarm: _last_warm = _wb
        OB = []; AC = []; LP = []; RW = []; TERM = []; TRUNC = []; VA = []
        ep_log = []; n_idle_steps = 0; n_walk_steps = 0
        mix["idle"] = 0; mix["walk"] = 0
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
            _mode = roll.cur_mode
            nobs, rew, term, trunc, comps, nc_p, nc_r = roll.step(a_np)
            if _mode == "idle": n_idle_steps += 1; mix["idle"] += 1
            else: n_walk_steps += 1; mix["walk"] += 1
            OB.append(ob.numpy()[0]); AC.append(a_np.copy()); LP.append(float(lp)); RW.append(rew)
            TERM.append(term); TRUNC.append(trunc); VA.append(float(v))
            if term or trunc:
                roll.ep_lens.append(roll.steps)
                _e = dict(roll.ep_contrib); _e["mode"] = _mode; _e["T"] = roll.steps
                ep_log.append(_e)
                roll.start(mode=next_mode())
        with torch.no_grad():
            last_v = float(critic(torch.as_tensor(roll.obs[None], dtype=torch.float32)))
        OB = np.asarray(OB, np.float32); AC = np.asarray(AC, np.float32)
        LP = np.asarray(LP); RW = np.asarray(RW); TERM = np.asarray(TERM); VA = np.asarray(VA)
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
                if kl > 1.5 * args.kl_target:
                    break
            if len(_kls) and _kls[-1] > 1.5 * args.kl_target:
                break
        if do_vwarm:
            vopt = torch.optim.Adam(critic.parameters(), lr=1e-3)
            for _ in range(40):
                mb = rng.integers(0, len(OB), 256)
                vq = critic(torch.from_numpy(OB[mb]))
                vlq = ((vq - torch.from_numpy(ret[mb])) ** 2).mean()
                if not torch.isfinite(vlq): break
                vopt.zero_grad(); vlq.backward(); vopt.step()
            _vwarm += 1
        mkl = float(np.mean(_kls)) if _kls else 0.0
        if mkl > 2.0 * args.kl_target: args.lr = max(args.lr_floor, args.lr * 0.7)
        elif mkl < 0.5 * args.kl_target: args.lr = min(args.lr_max, args.lr * 1.15)
        for g in opt.param_groups: g["lr"] = args.lr
        def _mean_mode(keys, mode):
            k = keys[0]
            v = [e[k] / max(e["steps"], 1) for e in ep_log if e["mode"] == mode]
            return float(np.mean(v)) if v else None
        def _ep_mode(key, mode):
            v = [e[key] for e in ep_log if e["mode"] == mode]
            return float(np.mean(v)) if v else None
        rec = {"it": it, "step": gstep, "rew": float(RW.mean()), "kl": mkl, "lr": args.lr,
               "surv_s": float(np.mean(roll.ep_lens[-20:])) / 30.0 if roll.ep_lens else None,
               "ncon_pol": float(np.mean(roll.nc_p)) if roll.nc_p else None,
               "ncon_ref": float(np.mean(roll.nc_r)) if roll.nc_r else None,
               "flight": float(np.mean(np.array(roll.nc_p) == 0)) if roll.nc_p else None,
               "anchor_w": aw, "p_idle": p_idle,
               "batch_idle_steps": n_idle_steps, "batch_walk_steps": n_walk_steps,
               "batch_idle_frac": round(n_idle_steps / max(1, n_idle_steps + n_walk_steps), 3),
               "n_ep": len(ep_log), "n_ep_idle": sum(1 for e in ep_log if e["mode"] == "idle"),
               "n_ep_walk": sum(1 for e in ep_log if e["mode"] == "walk"),
               "idle_surv_s": (float(np.mean([e["T"] for e in ep_log if e["mode"] == "idle"])) / 30.0 if any(e["mode"] == "idle" for e in ep_log) else None),
               "walk_surv_s": (float(np.mean([e["T"] for e in ep_log if e["mode"] == "walk"])) / 30.0 if any(e["mode"] == "walk" for e in ep_log) else None),
               "idle_pose": _mean_mode(("pose",), "idle"), "walk_pose": _mean_mode(("pose",), "walk"),
               "idle_contact": _mean_mode(("contact",), "idle"), "walk_contact": _mean_mode(("contact",), "walk"),
               "idle_alive": _mean_mode(("alive",), "idle"), "walk_alive": _mean_mode(("alive",), "walk"),
               "idle_com": _mean_mode(("com",), "idle"), "walk_com": _mean_mode(("com",), "walk"),
               "idle_anchor": _mean_mode(("anchor",), "idle"), "walk_anchor": _mean_mode(("anchor",), "walk"),
               "idle_flight": _mean_mode(("flight",), "idle"), "walk_flight": _mean_mode(("flight",), "walk"),
               "idle_lat": _mean_mode(("lat",), "idle"), "walk_lat": _mean_mode(("lat",), "walk"),
               "idle_yaw": _mean_mode(("yaw",), "idle"), "walk_yaw": _mean_mode(("yaw",), "walk"),
               "idle_steps": _ep_mode("steps", "idle"), "walk_steps": _ep_mode("steps", "walk")}
        logs.append(rec)
        if it % 5 == 0:
            print("it %3d step %7d rew %.3f kl %.4f lr %.1e | mix idle_steps %.0f%% (target %.0f%%) | idle_surv %.2f walk_surv %.2f | anchor %.2f t %.0fs" % (
                it, gstep, rec["rew"], mkl, args.lr, 100 * rec["batch_idle_frac"], 100 * p_idle,
                rec["idle_surv_s"] or -1, rec["walk_surv_s"] or -1, aw, time.time() - t0), flush=True)
            print("   idle: alive %+.2f pose %+.2f anchor %+.2f contact %+.2f com %+.2f flight %+.2f (steps %.0f)" % (
                rec["idle_alive"] or 0, rec["idle_pose"] or 0, rec["idle_anchor"] or 0, rec["idle_contact"] or 0,
                rec["idle_com"] or 0, rec["idle_flight"] or 0, rec["idle_steps"] or 0), flush=True)
            print("   walk: alive %+.2f pose %+.2f anchor %+.2f contact %+.2f com %+.2f flight %+.2f lat %+.3f yaw %+.3f (steps %.0f)" % (
                rec["walk_alive"] or 0, rec["walk_pose"] or 0, rec["walk_anchor"] or 0, rec["walk_contact"] or 0,
                rec["walk_com"] or 0, rec["walk_flight"] or 0, rec.get("walk_lat") or 0, rec.get("walk_yaw") or 0,
                rec["walk_steps"] or 0), flush=True)
        payload = {"state_dict": actor.state_dict(), "critic": critic.state_dict(), "obs_dim": obs_dim,
                   "act_dim": act_dim, "hidden": 256, "log_std": actor.log_std.detach().numpy().tolist(),
                   "iter": start_iter + it + 1, "global_step": gstep,
                   "note": "ppo_walkonly/lat: walk 21, world-CoM, w_lat/w_yaw optional"}
        torch.save(payload, args.out)
        if gstep % 100000 < args.rollout:
            torch.save(payload, args.out.replace(".pt", "_ck%dk.pt" % (gstep // 1000)))
        if gstep % 100000 < args.rollout or it == n_iter - 1:
            ev = eval_set(env, actor, cands, n_ep=args.eval_ep)
            st = eval_stand_work_nopush(env, actor, n_ep=args.eval_ep)
            st6 = eval_stand_work_push(env, actor, n_ep=args.eval_ep, push=6.0, push_prob=0.03)
            evlog.append({"step": gstep, "walk": ev, "stand": st, "stand_push6": st6, "anchor_w": aw, "p_idle": 0.0})
            json.dump(evlog, open(os.path.join(BC, args.eval_prefix + "_slices.json"), "w"), indent=1)
            json.dump(logs, open(os.path.join(BC, args.eval_prefix + "_log.json"), "w"), indent=1)
            s = ev["summary"]
            print("  EVAL@%d WALKING %.3f guard %.3f gait %.3f surv %.2f±%.2f MPJPE %.3f flight %.3f frozen %d | STAND_work %.2f±%.2f frac>=4 %.2f push6 %.2f±%.2f | anchor %.2f | walk_only" % (
                gstep, s["walking_survival"], s["walking_survival_guard"], s.get("gait_cycle_frac", -1), s["surv_mean"], s["surv_std"],
                s["mpjpe_mean"], s["flight_mean"], s["frozen_episodes"], st["surv_mean"], st["surv_std"], st["frac_ge_4s"],
                st6["surv_mean"], st6["surv_std"], aw), flush=True)
            # --- лестница микса (только по приказу: при зелёной ходьбе — на ступень; при падении ходьбы — больше idle)
            if False and not args.no_ladder:
                w_green = (s["walking_survival"] >= 0.02) and (s["frozen_episodes"] == 0)
                stand_ok = (st["surv_mean"] >= 4.0)
                old_p = p_idle
                LADDER = [0.5, 1.0 / 3.0, 0.25, 0.2]   # 1:1 -> 1:2 -> 1:3 -> 1:4 (меньше idle = больше walking)
                # приказ: ходьба падает -> меньше stand (вниз по лестнице); STAND падает при зелёной ходьбе -> больше stand;
                # оба живы к 200k -> микс на ступень вниз (1:1 -> 1:2)
                if not w_green:
                    p_idle = round(max(0.25, p_idle - 0.1), 3)      # меньше stand, не поднимать
                elif not stand_ok:
                    p_idle = 0.667                                  # 2:1 больше stand
                elif gstep >= 200000:
                    cur = min(range(len(LADDER)), key=lambda i: abs(LADDER[i] - p_idle))
                    p_idle = round(LADDER[min(cur + 1, len(LADDER) - 1)], 3)
                if p_idle != old_p:
                    ladder.append({"step": gstep, "from": old_p, "to": p_idle, "walk_green": bool(w_green), "stand_ok": bool(stand_ok)})
                    print("  MIX ladder: p_idle %.3f -> %.3f (walk_green %s, stand_ok %s)" % (old_p, p_idle, w_green, stand_ok), flush=True)
                json.dump(ladder, open(os.path.join(BC, "ppo_idle_ladder.json"), "w"), indent=1)
    print("done")


if __name__ == "__main__":
    main()
