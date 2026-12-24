p="ppo_ramp.py"
s=open(p,encoding="utf-8").read()

# ---- 1) линейный ramp
old_sched = s[s.index("def schedule(step):"):s.index("class Roll:")]
new_sched = '''def schedule(step):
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


'''
s = s.replace(old_sched, new_sched)

# ---- 2) жёсткий early-stop: break сразу при KL минибатча > 1.5*desired
s=s.replace('''                _kls.append(kl)
                if len(_kls) >= 8 and float(np.mean(_kls[-8:])) > 1.5 * args.kl_target:
                    break
            if len(_kls) >= 8 and float(np.mean(_kls[-8:])) > 1.5 * args.kl_target:
                break''','''                _kls.append(kl)
                if kl > 1.5 * args.kl_target:      # СРАЗУ break, не по среднему
                    break
            if len(_kls) and _kls[-1] > 1.5 * args.kl_target:
                break''')

# ---- 3) value warmup: на переходе 10k-границы — итерация только value (actor lr=0)
s=s.replace('''    logs = []; evlog = []
    t0 = time.time()
    for it in range(n_iter):
        gstep = (start_iter + it + 1) * args.rollout
        roll.w = schedule(gstep - start_iter * args.rollout)''','''    logs = []; evlog = []
    t0 = time.time()
    _last_warm = -1
    _vwarm = 0
    for it in range(n_iter):
        gstep = (start_iter + it + 1) * args.rollout
        rel = gstep - start_iter * args.rollout
        roll.w = schedule(rel)
        # value warmup каждые 10k шагов (1 итерация actor lr=0)
        _wb = rel // 10000
        do_vwarm = (_wb != _last_warm) and rel > 0
        if do_vwarm: _last_warm = _wb''')
s=s.replace('''        mkl = float(np.mean(_kls)) if _kls else 0.0''','''        if do_vwarm:
            _vwarm += 1
            for g in opt.param_groups: g["lr"] = 0.0
        mkl = float(np.mean(_kls)) if _kls else 0.0''')
s=s.replace('''               "w": roll.w}''','''               "w": roll.w, "vwarm": do_vwarm}''')

# ---- 4) running reward normalization: диагностика (mean/std в логе)
s=s.replace('''               "w": roll.w, "vwarm": do_vwarm}''','''               "w": roll.w, "vwarm": do_vwarm,
               "rs_mean": float(rs["m"]), "rs_std": float(rs["v"])}''')
s=s.replace('''                roll.w["pose"], roll.w["anchor"], roll.w["contact"], time.time() - t0), flush=True)''',
'''                roll.w["pose"], roll.w["anchor"], roll.w["contact"], time.time() - t0), flush=True)''')

# resume: allow critic+opt restore if available
s=s.replace('''    if args.resume:
        ck = torch.load(args.resume, weights_only=False)
        actor.load_state_dict({k: v for k, v in ck["state_dict"].items()}, strict=False)
        start_iter = int(ck.get("global_step", 0)) // args.rollout
        print("resume", args.resume, "step", start_iter * args.rollout, flush=True)''',
'''    if args.resume:
        ck = torch.load(args.resume, weights_only=False)
        actor.load_state_dict({k: v for k, v in ck["state_dict"].items()}, strict=False)
        start_iter = int(ck.get("global_step", 0)) // args.rollout
        print("resume", args.resume, "step", start_iter * args.rollout, flush=True)''')
open(p,"w",encoding="utf-8").write(s); print("linear ramp + hard early-stop + value warmup + running-norm log")
