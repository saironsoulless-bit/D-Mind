p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\ppo_track2.py"
s=open(p,encoding="utf-8").read()

s=s.replace('''    actor = Policy(ck["obs_dim"], ck["act_dim"], ck["hidden"])
    actor.load_state_dict(ck["state_dict"])
    # log_std по фактическому std выходов BC (по кэшу состояний)
    if args.resume:
        actor.log_std = nn.Parameter(torch.zeros(ck["act_dim"]))   # будет перезаписано state_dict
    _std_init = torch.full((ck["act_dim"],), 0.11)''',
'''    actor = Policy(ck["obs_dim"], ck["act_dim"], ck["hidden"])
    actor.log_std = nn.Parameter(torch.zeros(ck["act_dim"]))   # placeholder; ниже init/resume
    _sd = dict(ck["state_dict"]); _ls = _sd.pop("log_std", None)
    actor.load_state_dict(_sd, strict=False)
    if args.resume and _ls is not None:
        actor.log_std.data.copy_(torch.tensor(_ls, dtype=torch.float32))
    # log_std по фактическому std выходов BC (по кэшу состояний)
    _std_init = torch.full((ck["act_dim"],), 0.11)''')
s=s.replace('''    actor.log_std = nn.Parameter(torch.log(_std_init))
    # замороженный BC-якорь''','''    if not args.resume:
        actor.log_std = nn.Parameter(torch.log(_std_init))
    # замороженный BC-якорь''')
s=s.replace('''    critic = Critic(ck["obs_dim"]); critic.mean.copy_(actor.mean); critic.std.copy_(actor.std)
    opt = torch.optim.Adam(list(actor.parameters()) + list(critic.parameters()), lr=args.lr)

    roll = Roll(env, rows, rng, push=args.push, max_steps=150, lam_reg=0.0)''',
'''    critic = Critic(ck["obs_dim"]); critic.mean.copy_(actor.mean); critic.std.copy_(actor.std)
    opt = torch.optim.Adam(list(actor.parameters()) + list(critic.parameters()), lr=args.lr)
    if args.resume:
        try:
            critic.load_state_dict(ck["critic"]); print("resume: critic restored", flush=True)
        except Exception as _e:
            print("resume critic load failed", _e, flush=True)
        try:
            opt.load_state_dict(ck["opt"]); print("resume: optimizer restored", flush=True)
        except Exception as _e:
            print("resume opt load failed", _e, flush=True)
        start_iter = int(ck.get("global_step", 0)) // args.rollout
        args.lr = max(args.lr_floor, args.lr)      # пол 5e-5 (permanent)
        for g in opt.param_groups: g["lr"] = args.lr
        print("resume: start_iter", start_iter, "lr ->", args.lr, flush=True)

    roll = Roll(env, rows, rng, push=args.push, max_steps=150, lam_reg=0.0)''')
s=s.replace('''    n_iter = args.steps // args.rollout
    slices = list(range(200000, 2500001, 200000))''','''    n_iter = args.steps // args.rollout
    _start_g = start_iter * args.rollout
    slices = [x for x in range(200000, 2500001, 200000) if x > _start_g]''')
s=s.replace('''        gstep = (it + 1) * args.rollout
        lam_reg = min(1.0, (it + 1) * args.rollout / max(1, args.warmup))
        roll.lam_reg = lam_reg
        beta = args.bc_beta * max(0.0, 1.0 - (it + 1) * args.rollout / max(1, args.warmup))''',
'''        gstep = (start_iter + it + 1) * args.rollout
        lam_reg = min(1.0, gstep / max(1, args.warmup))
        roll.lam_reg = lam_reg
        beta = args.bc_beta * max(0.0, 1.0 - gstep / max(1, args.warmup))''')
s=s.replace('"iter": it + 1, "global_step": gstep,','"iter": start_iter + it + 1, "global_step": gstep,')
s=s.replace('''            print("it %3d step %6d rew %.4f±%.3f kl %.4f clip %.3f ent %.1f vl %.3f lr %.1e surv %.1f t %.0fs" % (
                it, gstep,''','''            print("it %3d step %6d rew %.4f±%.3f kl %.4f clip %.3f ent %.1f vl %.3f lr %.1e surv %.1f t %.0fs" % (
                start_iter + it, gstep,''')
open(p,"w",encoding="utf-8").write(s); print("resume wired in ppo_track2")
