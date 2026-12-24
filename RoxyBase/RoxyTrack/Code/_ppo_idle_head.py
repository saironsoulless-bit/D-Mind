"""ppo_idle.py — idle-tracking (neutral_idle_loop_001/A073) + walking, микс 1:1, мировой CoM, warm start balance_work_baked.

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
from world_com import support_margin, R_COM_SCALE, MARGIN0  # noqa: E402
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
        self.idle_rows = [r for r in rows if r.get("mode") == "idle"]
        self.walk_rows = [r for r in rows if r.get("mode") != "idle"]
        self.com_scale = R_COM_SCALE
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
        self.contrib = {"alive": [], "prog": [], "pose": [], "anchor": [], "contact": [], "other": [], "com": [], "flight": []}
        self.gr_anchor = {"legs": [], "torso": [], "arms": []}
        self.ep_contrib = {"alive": 0.0, "prog": 0.0, "pose": 0.0, "anchor": 0.0, "contact": 0.0, "other": 0.0, "steps": 0, "com": 0.0, "flight": 0.0, "mode": "walk"}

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
        self.ep_contrib = {"alive": 0.0, "prog": 0.0, "pose": 0.0, "anchor": 0.0, "contact": 0.0, "other": 0.0, "steps": 0, "com": 0.0, "flight": 0.0, "mode": "walk"}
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
        _com_t = w["com"] * c["r_com"]
        _contact_t = w["contact"] * c["r_contact"]
        _flight_t = -w["flight"] * c["flight_pen"]
        rew = (_pose_t + w["vel"] * c["r_v"] + w["ee"] * c["r_ee"] + _com_t
               + w["root"] * (c["r_root_pos"] + c["r_root_vel"]) + w["cp"] * c["r_cp"]
               + _contact_t + _flight_t + _alive_t + RDM.W_TILT * c["r_tilt"] + RDM.W_FOOT * c["r_foot"]
               - RDM.W_JERK * c["r_jerk"] + _anchor_t)
        # ---- potential-based shaping: root-progress F = w_prog*(d_t - d_{t+1}), d = ||r_pol(x,z) - r_ref(x,z)||
        _d_now = float(np.linalg.norm(env.d.qpos[[0, 2]] - env.Q[t][[0, 2]]))
        _F = float(self.w_prog) * (float(self._d_prev) - _d_now) if self.w_prog > 0 else 0.0
        self._d_prev = _d_now
        rew += _F
        self.contrib["alive"].append(_alive_t); self.contrib["prog"].append(_F); self.contrib["pose"].append(_pose_t)
        self.contrib["anchor"].append(_anchor_t); self.contrib["contact"].append(_contact_t)
        self.contrib["com"].append(_com_t); self.contrib["flight"].append(_flight_t)
        self.contrib["other"].append(rew - _alive_t - _F - _pose_t - _anchor_t - _contact_t - _flight_t - _com_t)
        _ec = self.ep_contrib
        _ec["alive"] += _alive_t; _ec["prog"] += _F; _ec["pose"] += _pose_t; _ec["anchor"] += _anchor_t
        _ec["contact"] += _contact_t; _ec["other"] += (rew - _alive_t - _F - _pose_t - _anchor_t - _contact_t - _flight_t - _com_t); _ec["steps"] += 1
        _ec["com"] += _com_t; _ec["flight"] += _flight_t; _ec["mode"] = self.cur_mode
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


