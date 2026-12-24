p="ppo_walk.py"
s=open(p,encoding="utf-8").read()

# --- Roll.__init__: w_prog + contrib tracking
s=s.replace('''        self.adaptive = False; self.tau = 0.10; self.w_min = 0.25; self.w_max = 0.65
''','''        self.adaptive = False; self.tau = 0.10; self.w_min = 0.25; self.w_max = 0.65
        self.w_prog = 0.0
        self.contrib = {"alive": [], "prog": [], "pose": [], "anchor": [], "contact": [], "other": []}
        self.ep_contrib = {"alive": 0.0, "prog": 0.0, "pose": 0.0, "anchor": 0.0, "contact": 0.0, "other": 0.0, "steps": 0}
''')

# --- start(): init d_prev + ep_contrib reset
s=s.replace('''        self.steps = 0; self.prev_a = None; self.obs = env.obs()
        self._prev_com = env.d.subtree_com[1].copy()
        return self.obs''','''        self.steps = 0; self.prev_a = None; self.obs = env.obs()
        self._prev_com = env.d.subtree_com[1].copy()
        _f0 = int(env.frame)
        self._d_prev = float(np.linalg.norm(env.d.qpos[[0, 2]] - env.Q[min(_f0, env.T - 1)][[0, 2]]))
        self.ep_contrib = {"alive": 0.0, "prog": 0.0, "pose": 0.0, "anchor": 0.0, "contact": 0.0, "other": 0.0, "steps": 0}
        return self.obs''')

# --- step(): compute F and add
s=s.replace('''        rew = (_wt * c["r_pose"] + w["vel"] * c["r_v"] + w["ee"] * c["r_ee"] + w["com"] * c["r_com"]
               + w["root"] * (c["r_root_pos"] + c["r_root_vel"]) + w["cp"] * c["r_cp"]
               + w["contact"] * c["r_contact"] - w["flight"] * c["flight_pen"]
               + RDM.W_ALIVE * c["r_alive"] + RDM.W_TILT * c["r_tilt"] + RDM.W_FOOT * c["r_foot"]
               - RDM.W_JERK * c["r_jerk"] - w["anchor"] * float(np.mean(np.asarray(a) ** 2)))''',
'''        _pose_t = _wt * c["r_pose"]; _alive_t = RDM.W_ALIVE * c["r_alive"]
        _anchor_t = -w["anchor"] * float(np.mean(np.asarray(a) ** 2)); _contact_t = w["contact"] * c["r_contact"] - w["flight"] * c["flight_pen"]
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
        _ec["contact"] += _contact_t; _ec["other"] += (rew - _alive_t - _F - _pose_t - _anchor_t - _contact_t); _ec["steps"] += 1''')

# --- args + wiring
s=s.replace('''    ap.add_argument("--ent", type=float, default=0.005)''','''    ap.add_argument("--ent", type=float, default=0.005)
    ap.add_argument("--w_prog", type=float, default=0.0)   # potential-based root-progress shaping''')
s=s.replace('''    roll.adaptive = False
    roll.tau = args.tau; roll.w_min = args.w_min; roll.w_max = args.w_max''','''    roll.adaptive = False
    roll.tau = args.tau; roll.w_min = args.w_min; roll.w_max = args.w_max
    roll.w_prog = float(args.w_prog)
    print("root-progress shaping w_prog = %.2f" % roll.w_prog, flush=True)''')
open(p,"w",encoding="utf-8").write(s); print("root-progress term implemented")
