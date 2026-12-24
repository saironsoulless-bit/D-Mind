import re
p="balance_work.py"; s=open(p,encoding="utf-8").read()

# 1) header doc
s=s.replace("- reward = 1.0·alive + 0.3·tilt + 0.3·CoM(root-relative) − 0.5·anchor_work (anchor = mean(((q−q_work)/half_range)²)), БЕЗ jerk;",
"- reward = 1.0·alive + 0.3·tilt + 0.3·CoM(world CoM vs support polygon, margin) − 0.5·anchor_work, БЕЗ jerk;")

# 2) support-margin helpers
s=s.replace('''W_ALIVE, W_TILT, W_COM, W_ANCHOR = 1.0, 0.3, 0.3, 0.5
SIG_COM = 0.15''','''W_ALIVE, W_TILT, W_COM, W_ANCHOR = 1.0, 0.3, 0.3, 0.5
SIG_COM = 0.15
MARGIN0 = 0.0925   # запас CoM в рабочей стойке на старте (замерено diag_balance_stand_work.py)


def _hull(P):
    P = sorted(set(map(tuple, P)))
    if len(P) < 3:
        return P

    def cross(o, a, b):
        return (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])
    lo = []
    for q in P:
        while len(lo) >= 2 and cross(lo[-2], lo[-1], q) <= 0:
            lo.pop()
        lo.append(q)
    up = []
    for q in reversed(P):
        while len(up) >= 2 and cross(up[-2], up[-1], q) <= 0:
            up.pop()
        up.append(q)
    return lo[:-1] + up[:-1]


def support_margin(env):
    """Горизонтальный запас мирового CoM до границы опорного полигона (м). <0 — CoM вне опоры.
    Диагностика 12-24: root-relative CoM слеп к падению (r_com .98 при margin -.57) — поэтому мировая система."""
    m = env.m
    ys = env._sole_heights(env.d)
    pts = []
    for i, g in enumerate(env._sole):
        if ys[i] < 0.01:
            c = env.d.geom_xpos[g]; R = env.d.geom_xmat[g].reshape(3, 3)
            ax = R[:, 2] * m.geom_size[g, 1]
            for sgn in (-1, 1):
                pts.append((c[0] + sgn * ax[0], c[2] + sgn * ax[2]))
    if len(pts) < 2:
        return -0.5
    H = _hull(pts); com = env.d.subtree_com[1]
    best = 1e9; inside = True
    for i in range(len(H)):
        a = H[i]; b = H[(i + 1) % len(H)]
        ex, ez = b[0] - a[0], b[1] - a[1]; L = np.hypot(ex, ez)
        if L < 1e-9:
            continue
        nx, nz = -ez / L, ex / L
        d = (com[0] - a[0]) * nx + (com[2] - a[1]) * nz
        if d < 0:
            inside = False
        best = min(best, d)
    return float(best if inside else -abs(best))''')

# 3) Roll step: world-CoM margin reward instead of root-relative gaussian
s=s.replace('''        com = env.d.subtree_com[1]
        # цель CoM: смещение CoM относительно root сохраняется как в рабочей стойке на старте
        tgt = env.d.qpos[0:3] + (self.com0 - self.root0)
        ce = com[[0, 2]] - tgt[[0, 2]]
        r_alive = 1.0 if (h >= ET_H and up >= ET_UP) else 0.0
        r_tilt = max(0.0, 1.0 - abs(np.degrees(np.arccos(np.clip(up, -1, 1)))) / 60.0)
        r_com = float(np.exp(-float(ce @ ce) / (2 * SIG_COM ** 2)))''','''        margin = support_margin(env)
        r_alive = 1.0 if (h >= ET_H and up >= ET_UP) else 0.0
        r_tilt = max(0.0, 1.0 - abs(np.degrees(np.arccos(np.clip(up, -1, 1)))) / 60.0)
        # CoM: мировой CoM против опорного полигона. 1.0 = запас >= MARGIN0 (как в стойке на старте), 0 = на границе/вне.
        r_com = float(np.clip(margin / MARGIN0, 0.0, 1.0))''')
s=s.replace('''        self.agg["anchor"] += anchor; self.agg["steps"] += 1; self.agg["ret"] += rew; self.agg["n"] += 1''',
'''        self.agg["anchor"] += anchor; self.agg["steps"] += 1; self.agg["ret"] += rew; self.agg["n"] += 1
        self.agg["margin"] = self.agg.get("margin", 0.0) + margin''')
s=s.replace('''        self.agg = {"alive": 0.0, "tilt": 0.0, "com": 0.0, "anchor": 0.0, "steps": 0.0, "ret": 0.0, "n": 0}''',
'''        self.agg = {"alive": 0.0, "tilt": 0.0, "com": 0.0, "anchor": 0.0, "steps": 0.0, "ret": 0.0, "n": 0, "margin": 0.0}''')

# 4) da include margin
s=s.replace('''        da = {k: (roll.agg[k] - a0[k]) / max(1.0, roll.agg["n"] - a0["n"]) for k in ("alive", "tilt", "com", "anchor", "ret")}''',
'''        da = {k: (roll.agg[k] - a0[k]) / max(1.0, roll.agg["n"] - a0["n"]) for k in ("alive", "tilt", "com", "anchor", "ret")}
        da["margin"] = (roll.agg.get("margin", 0.0) - a0.get("margin", 0.0)) / max(1.0, roll.agg["n"] - a0["n"])''')
s=s.replace('''               "anchor": da["anchor"], "ret_per_step": da["ret"],''','''               "anchor": da["anchor"], "margin": da["margin"], "ret_per_step": da["ret"],''')

# 5) default sigma 0.03 (по приказу)
s=s.replace('''    ap.add_argument("--sigma", type=float, default=0.0005)''','''    ap.add_argument("--sigma", type=float, default=0.03)''')

# 6) checkpoints every 50k with right names; eval zero-vs-learned each 50k
s=s.replace('''        if it % 25 == 24:
            torch.save({"state_dict": actor.state_dict(), "obs_dim": obs_dim, "act_dim": act_dim, "hidden": 256,
                        "base": q_work.tolist(), "log_std": actor.log_std.detach().numpy().tolist(),
                        "note": "balance-work ck", "iter": it + 1, "global_step": (it + 1) * args.rollout},
                       args.out.replace(".pt", "_ck%d.pt" % ((it + 1) * args.rollout // 1000)))
        if it % 10 == 9:
            ev = eval_stand_work(env, ractor, n_ep=50)
            evp = eval_stand_work(env, ractor, n_ep=50, push=args.push, push_prob=args.push_prob)
            json.dump({"eval": ev, "eval_push": evp, "log": logs}, open(os.path.join(BC, "balance_work_eval.json"), "w"), indent=1)
            print("   EVAL STAND_work: %s | with pushes: %s" % (json.dumps(ev), json.dumps(evp)), flush=True)''',
'''        _gstep = (it + 1) * args.rollout
        if _gstep % 50000 == 0:
            torch.save({"state_dict": actor.state_dict(), "obs_dim": obs_dim, "act_dim": act_dim, "hidden": 256,
                        "base": q_work.tolist(), "log_std": actor.log_std.detach().numpy().tolist(),
                        "note": "balance-work ck (residual around q_rest_work)", "iter": it + 1,
                        "global_step": _gstep}, args.out.replace(".pt", "_ck%dk.pt" % (_gstep // 1000)))
            ev = eval_stand_work(env, ractor, n_ep=50)
            evp = eval_stand_work(env, ractor, n_ep=50, push=args.push, push_prob=args.push_prob)
            zp = eval_constant_push(env, q_work, n_ep=50, push=args.push, push_prob=args.push_prob)
            sl = {"step": _gstep, "eval": ev, "eval_push": evp, "zero_push": zp, "log": [r for r in logs if r["step"] == _gstep]}
            evlog.append(sl)
            json.dump({"slices": evlog, "log": logs}, open(os.path.join(BC, "balance_work_eval.json"), "w"), indent=1)
            print("   EVAL@%d STAND_work %s | push: %s | ZERO push: %s" % (_gstep, json.dumps(ev), json.dumps(evp), json.dumps(zp)), flush=True)''')

# 7) eval_constant_push helper
s=s.replace('''def eval_constant(env, q_work, n_ep=50, seconds=5.0):''','''def eval_constant_push(env, q_work, n_ep=50, seconds=5.0, push=6.0, push_prob=0.03, seed=7):
    """zero-policy (ctrl=q_rest_work constant) с теми же толчками, что в обучении."""
    rng = np.random.default_rng(seed + 1000)
    env._cache.clear(); env.set_clip(STAND_WORK); T = env.T
    sv = []
    for e in range(n_ep):
        env.reset(frame=0)
        for k in range(int(seconds * 30)):
            if push > 0 and rng.random() < push_prob:
                j = rng.uniform(-1, 1, 2) * push
                env.d.qvel[0] += j[0] / 96.74; env.d.qvel[2] += j[1] / 96.74
            env.step(np.clip(q_work, env.lo, env.hi))
            if env.d.qpos[1] < ET_H: break
        sv.append((k + 1) / 30.0)
    return {"surv_mean": round(float(np.mean(sv)), 2), "surv_std": round(float(np.std(sv)), 2),
            "n_ep": n_ep, "frac_ge_4s": round(float(np.mean(np.array(sv) >= 4.0)), 2)}


def eval_constant(env, q_work, n_ep=50, seconds=5.0):''')

# 8) init evlog and final eval uses slices
s=s.replace('''    logs = []
    # контроль zero vs learned ДО старта''','''    logs = []; evlog = []
    # контроль zero vs learned ДО старта''')
open(p,"w",encoding="utf-8").write(s)
import ast; ast.parse(s); print("balance_work patched: world CoM margin + sigma .03 + 50k slices")
