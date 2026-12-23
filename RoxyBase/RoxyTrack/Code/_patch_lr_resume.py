p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\ppo_track2.py"
s=open(p,encoding="utf-8").read()

# --- fix lr controller: symmetric, with permanent floor 5e-5 and cap 1e-4
old='''        if mkl > 1.5 * args.desired_kl: args.lr = max(1e-6, args.lr / 1.5)
        elif mkl < 0.5 * args.desired_kl: args.lr = min(1e-3, args.lr * 1.2)
        if gstep < 100000:
            args.lr = max(args.lr, 3e-5)   # не даём lr упасть ниже 3e-5 на старте
        for g in opt.param_groups: g["lr"] = args.lr'''
new='''        # --- адаптация только по KL (clip не участвует), симметрично, с постоянным полом
        kl_lo = args.desired_kl            # 0.02
        kl_hi = 2.0 * args.desired_kl      # 0.04
        if mkl > kl_hi:
            args.lr *= 0.5
        elif mkl < kl_lo:
            args.lr *= 1.1
        args.lr = min(args.lr_max, max(args.lr_floor, args.lr))   # постоянный пол и потолок
        for g in opt.param_groups: g["lr"] = args.lr'''
assert old in s; s=s.replace(old,new)
s=s.replace('ap.add_argument("--desired_kl", type=float, default=0.02)',
'ap.add_argument("--desired_kl", type=float, default=0.02)\n    ap.add_argument("--lr_floor", type=float, default=5e-5)\n    ap.add_argument("--lr_max", type=float, default=1e-4)')
s=s.replace('    ap.add_argument("--init", default=os.path.join(BC, "bc_policy.pt"))',
'    ap.add_argument("--init", default=os.path.join(BC, "bc_policy.pt"))\n    ap.add_argument("--resume", default="")')

# --- resume support
old2 = '''    ck = torch.load(args.init, weights_only=False)
    actor = Policy(ck["obs_dim"], ck["act_dim"], ck["hidden"])
    actor.load_state_dict(ck["state_dict"])'''
new2 = '''    start_iter = 0
    ck = torch.load(args.resume if args.resume else args.init, weights_only=False)
    actor = Policy(ck["obs_dim"], ck["act_dim"], ck["hidden"])
    actor.load_state_dict(ck["state_dict"])'''
assert old2 in s; s=s.replace(old2,new2)
# skip BC log_std init when resuming (state_dict содержит log_std)
s=s.replace('''    _std_init = torch.full((ck["act_dim"],), 0.11)''','''    if args.resume:
        actor.log_std = nn.Parameter(torch.zeros(ck["act_dim"]))   # будет перезаписано state_dict
    _std_init = torch.full((ck["act_dim"],), 0.11)''')
open(p,"w",encoding="utf-8").write(s); print("lr fix + resume args")
