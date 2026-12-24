src=open("balance_only.py",encoding="utf-8").read()
s=src
# 1) zero-initialized output layer + small sigma + reflex
s=s.replace('''    actor = Policy(obs_dim, act_dim, 256)
    with torch.no_grad():
        actor.mean.zero_(); actor.std.fill_(1.0)
    actor.log_std = nn.Parameter(torch.full((act_dim,), float(np.log(0.25))))''',
'''    actor = Policy(obs_dim, act_dim, 256)
    with torch.no_grad():
        actor.mean.zero_(); actor.std.fill_(1.0)
    # ВЫХОД = НУЛИ (старт = стоять прямо: ctrl=0 == rest pose), не BC
    with torch.no_grad():
        actor.net[-1].weight.zero_(); actor.net[-1].bias.zero_()
    actor.log_std = nn.Parameter(torch.full((act_dim,), float(np.log(args.sigma))))''')
s=s.replace('ap.add_argument("--seed", type=int, default=0)','ap.add_argument("--seed", type=int, default=0)\n    ap.add_argument("--sigma", type=float, default=0.03)\n    ap.add_argument("--reflex_scale", type=float, default=0.3)')
# reflex enable with scale
s=s.replace('''    env = RoxyTrackEnv()
    rows = []''','''    env = RoxyTrackEnv()
    if args.reflex_scale > 0:
        _r = env.ensure_reflex(True, True)
        _r.spring *= args.reflex_scale; _r.damper *= args.reflex_scale; _r.vest_k *= args.reflex_scale
    rows = []''')
# reward: + jerk penalty, и убрать CoM? CoM остаётся; jerk надо добавить в BalanceRoll
s=s.replace('''W_ALIVE, W_TILT, W_COM = 1.0, 0.3, 0.3
SIG_COM = 0.15''','''W_ALIVE, W_TILT, W_COM = 1.0, 0.3, 0.3
W_JERK = 0.01
SIG_COM = 0.15''')
s=s.replace('''        env.step(a); self.steps += 1
        h = float(env.d.qpos[1])''','''        prev = self.prev_a if self.prev_a is not None else np.zeros(48)
        env.step(a); self.steps += 1
        self.prev_a = np.asarray(a, float).copy()
        h = float(env.d.qpos[1])''')
s=s.replace('''        rew = W_ALIVE * r_alive + W_TILT * r_tilt * r_alive + W_COM * r_com * r_alive''',
'''        jerk = float(np.mean((np.asarray(a, float) - prev) ** 2))
        rew = W_ALIVE * r_alive + W_TILT * r_tilt * r_alive + W_COM * r_com * r_alive - W_JERK * jerk''')
s=s.replace('''        self.steps = 0; self.obs = env.obs()''','''        self.steps = 0; self.prev_a = None; self.obs = env.obs()''')
# KL early-stop per minibatch
s=s.replace('''                loss = pi + 0.5 * vl - args.ent * dist.entropy().sum(-1).mean()
                opt.zero_grad(); loss.backward(); torch.nn.utils.clip_grad_norm_(list(actor.parameters()) + list(critic.parameters()), 1.0); opt.step()''',
'''                loss = pi + 0.5 * vl - args.ent * dist.entropy().sum(-1).mean()
                with torch.no_grad():
                    lr_ = nl - old
                    kl = float(((ratio - 1) - lr_).mean())
                opt.zero_grad(); loss.backward(); torch.nn.utils.clip_grad_norm_(list(actor.parameters()) + list(critic.parameters()), 1.0); opt.step()
                _kls.append(kl)
            if len(_kls) and float(np.mean(_kls[-8:])) > 1.5 * args.kl_target:
                break''')
s=s.replace('''        idx = np.arange(args.rollout)
        for ep in range(args.epochs):''','''        idx = np.arange(args.rollout)
        _kls = []
        for ep in range(args.epochs):''')
s=s.replace('ap.add_argument("--sigma", type=float, default=0.03)','ap.add_argument("--sigma", type=float, default=0.03)\n    ap.add_argument("--kl_target", type=float, default=0.02)')
# note + eval criteria
s=s.replace('"note": "balance-only: reward = alive+tilt+CoM, no tracking"','"note": "balance-pretrain: zero-init output, sigma small, reward alive+tilt+CoM+jerk, reflexes 0.30x"')
open("balance_pretrain.py","w",encoding="utf-8").write(s); print("balance_pretrain.py written")
