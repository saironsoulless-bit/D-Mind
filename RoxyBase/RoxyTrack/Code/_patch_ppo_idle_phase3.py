s=open('ppo_idle.py',encoding='utf-8').read()

# 1) add flags
old='''    ap.add_argument("--p_idle", type=float, default=0.5)      # доля idle-эпизодов (микс 1:1)'''
new='''    ap.add_argument("--p_idle", type=float, default=0.5)      # доля idle-эпизодов (микс 1:1)
    ap.add_argument("--anchor_idle_only", type=int, default=0)  # 1 = anchor_work только в idle-режиме (mode-conditional)
    ap.add_argument("--kl_auto_sigma", type=int, default=0)     # 1 = kl_target *= (sigma/0.03)^2 (авто-цель по sigma)'''
assert old in s
s=s.replace(old,new,1)

# 2) Roll init: anchor_idle_only default False
old='''        self.p_idle = float(p_idle); self.push_prob = float(push_prob); self.cur_mode = "walk"'''
new='''        self.p_idle = float(p_idle); self.push_prob = float(push_prob); self.cur_mode = "walk"
        self.anchor_idle_only = False'''
assert old in s
s=s.replace(old,new,1)

# 3) step: mode-conditional anchor (idle only)
old='''        if self.anchor_form in ("rest", "work"):
            _qref = self.q_rest_work if self.anchor_form == "work" else self.q_rest'''
new='''        _anchor_on = (self.anchor_form in ("rest", "work")) and (not self.anchor_idle_only or self.cur_mode == "idle")
        if _anchor_on:
            _qref = self.q_rest_work if self.anchor_form == "work" else self.q_rest'''
assert old in s
s=s.replace(old,new,1)
old='''        else:
            _anchor_t = -w["anchor"] * float(np.mean(np.asarray(a) ** 2))
        _com_t = w["com"] * c["r_com"]'''
new='''        elif self.anchor_form in ("rest", "work"):
            _anchor_t = 0.0   # mode-conditional: в walk-режиме anchor не применяется
        else:
            _anchor_t = -w["anchor"] * float(np.mean(np.asarray(a) ** 2))
        _com_t = w["com"] * c["r_com"]'''
assert old in s
s=s.replace(old,new,1)

# 4) after args parse: auto-KL by sigma and roll flag
old='''    torch.manual_seed(args.seed); np.random.seed(args.seed)
    rng = np.random.default_rng(args.seed)
    env = RoxyTrackEnv()
    if args.reflex_scale > 0:
        r = env.ensure_reflex(True, True)
        r.spring *= args.reflex_scale; r.damper *= args.reflex_scale; r.vest_k *= args.reflex_scale
    cands = json.load(open(os.path.join(BC, "stable_candidates_v2.json"), encoding="utf-8"))["selected_clips"]'''
new='''    torch.manual_seed(args.seed); np.random.seed(args.seed)
    rng = np.random.default_rng(args.seed)
    if args.kl_auto_sigma:
        # KL ~ (dmu/sigma)^2/2: целевая KL масштабируется квадратом сигмы (0.08 при sigma=0.03)
        args.kl_target = args.kl_target * (args.sigma / 0.03) ** 2
        print("auto-KL: kl_target = %.5f for sigma %.4f" % (args.kl_target, args.sigma), flush=True)
    env = RoxyTrackEnv()
    if args.reflex_scale > 0:
        r = env.ensure_reflex(True, True)
        r.spring *= args.reflex_scale; r.damper *= args.reflex_scale; r.vest_k *= args.reflex_scale
    cands = json.load(open(os.path.join(BC, "stable_candidates_v2.json"), encoding="utf-8"))["selected_clips"]'''
assert old in s
s=s.replace(old,new,1)

old='''    roll.w_prog = float(args.w_prog)
    n_iter = args.steps // args.rollout'''
new='''    roll.w_prog = float(args.w_prog)
    roll.anchor_idle_only = bool(args.anchor_idle_only)
    print("anchor_idle_only=%s  sigma=%.4f  kl_target=%.5f" % (roll.anchor_idle_only, args.sigma, args.kl_target), flush=True)
    n_iter = args.steps // args.rollout'''
assert old in s
s=s.replace(old,new,1)

# 5) anchor schedule override: for fine-tune use constant anchor_w (no 200k/400k ladder) via flag --anchor_const
old='''    ap.add_argument("--anchor_idle_only", type=int, default=0)'''
new='''    ap.add_argument("--anchor_const", type=float, default=-1.0)   # >=0: фиксированный вес anchor (без расписания)
    ap.add_argument("--anchor_idle_only", type=int, default=0)'''
assert old in s
s=s.replace(old,new,1)
old='''        aw = anchor_w_for(gstep) if (args.anchor_w < 0) else min(args.anchor_w, anchor_w_for(gstep)) if False else anchor_w_for(gstep)'''
new='''        aw = float(args.anchor_const) if args.anchor_const >= 0 else anchor_w_for(gstep)'''
assert old in s
s=s.replace(old,new,1)
open('ppo_idle.py','w',encoding='utf-8').write(s)
import ast; ast.parse(s); print('phase3 flags patched: anchor_idle_only, kl_auto_sigma, anchor_const')
