p="ppo_walk.py"
s=open(p,encoding="utf-8").read()

# 1) Roll.__init__: q0 + half-range
s=s.replace('''        self.w_prog = 0.0
        self.contrib =''','''        self.w_prog = 0.0
        # anchor (b): отклонение qpos от rest (qpos0), нормированное на полуширину лимитов
        self.q_rest = env.m.qpos0[env.qadr].copy()
        self.half_range = np.maximum((env.hi - env.lo) / 2.0, 1e-6)
        self.anchor_form = "rest"   # "rest" = вариант (б); "action" = старая форма a^2
        self.contrib =''')

# 2) step(): anchor formula
s=s.replace('''        _anchor_t = -w["anchor"] * float(np.mean(np.asarray(a) ** 2)); _contact_t = w["contact"] * c["r_contact"] - w["flight"] * c["flight_pen"]''',
'''        if self.anchor_form == "rest":
            # anchor (b): наказание за позу, отличную от rest (qpos0), нормированное на полуширину лимитов
            _aq = (env.d.qpos[env.qadr] - self.q_rest) / self.half_range
            _anchor_t = -w["anchor"] * float(np.mean(_aq ** 2))
        else:
            _anchor_t = -w["anchor"] * float(np.mean(np.asarray(a) ** 2))
        _contact_t = w["contact"] * c["r_contact"] - w["flight"] * c["flight_pen"]''')

# 3) args
s=s.replace('''    ap.add_argument("--w_prog", type=float, default=0.0)   # potential-based root-progress shaping''',
'''    ap.add_argument("--w_prog", type=float, default=0.0)   # potential-based root-progress shaping
    ap.add_argument("--anchor_w", type=float, default=0.02)   # вес anchor (для fixed_weights)
    ap.add_argument("--anchor_form", type=str, default="rest")   # "rest" = вариант (б) / "action" = старая a^2''')

# 4) main: fixed weights use anchor_w and anchor_form
s=s.replace('''        roll.w = dict(pose=0.65, anchor=0.02, contact=0.25, flight=0.20, root=0.15, vel=0.10,
                      ee=0.15, com=0.10, cp=0.08)''',
'''        roll.w = dict(pose=0.65, anchor=float(args.anchor_w), contact=0.25, flight=0.20, root=0.15, vel=0.10,
                      ee=0.15, com=0.10, cp=0.08)''')
s=s.replace('''    roll.adaptive = False
    roll.tau = args.tau; roll.w_min = args.w_min; roll.w_max = args.w_max''',
'''    roll.adaptive = False
    roll.anchor_form = args.anchor_form
    print("anchor form=%s weight=%.3f" % (roll.anchor_form, args.anchor_w), flush=True)
    roll.tau = args.tau; roll.w_min = args.w_min; roll.w_max = args.w_max''')
# also initial roll.w from schedule overwritten; fine since fixed_weights true.
open(p,"w",encoding="utf-8").write(s); print("anchor(b) patched")
