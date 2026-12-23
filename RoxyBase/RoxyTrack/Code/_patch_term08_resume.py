p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\ppo_track.py"
s=open(p,encoding="utf-8").read()
s=s.replace("args_mpjpe_term = 0.50   # м","args_mpjpe_term = 0.80   # м (поднято с 0.5, чтобы не обрезать эпизод раньше времени)")
s=s.replace("if hs[-1] < 0.60 or mp[-1] > 0.50 or env.frame >= env.T - 1: break","if hs[-1] < 0.60 or mp[-1] > 0.80 or env.frame >= env.T - 1: break")
# resume support
s=s.replace('    ap.add_argument("--init", default=os.path.join(BC, "bc_policy.pt"))',
'    ap.add_argument("--init", default=os.path.join(BC, "bc_policy.pt"))\n    ap.add_argument("--resume", default="")')
s=s.replace('''    ck = torch.load(args.init, weights_only=False)
    actor = Policy(ck["obs_dim"], ck["act_dim"], ck["hidden"]); actor.load_state_dict(ck["state_dict"])
    actor.log_std = nn.Parameter(torch.full((ck["act_dim"],), -1.8))''',
'''    if args.resume:
        ck = torch.load(args.resume, weights_only=False)
        actor = Policy(ck["obs_dim"], ck["act_dim"], ck["hidden"])
        actor.log_std = nn.Parameter(torch.full((ck["act_dim"],), -1.8))
        sd = dict(ck["state_dict"])
        actor.load_state_dict(sd)
        start_iter = int(ck.get("iter", 0))
        print("resume from", args.resume, "iter", start_iter, flush=True)
    else:
        ck = torch.load(args.init, weights_only=False)
        actor = Policy(ck["obs_dim"], ck["act_dim"], ck["hidden"]); actor.load_state_dict(ck["state_dict"])
        actor.log_std = nn.Parameter(torch.full((ck["act_dim"],), -1.8))
        start_iter = 0''')
s=s.replace('    slices = [50000, 100000, 200000, 400000, 800000, 1000000]','    _base = start_iter * args.rollout\n    slices = [_base + 50000, _base + 100000, _base + 150000, _base + 200000, _base + 300000]\n    slices = [x for x in slices if x <= (start_iter + n_iter) * args.rollout]')
s=s.replace('    n_iter = args.steps // args.rollout\n    t0 = time.time(); logs = []','    n_iter = args.steps // args.rollout\n    t0 = time.time(); logs = []')
open(p,"w",encoding="utf-8").write(s); print("termination 0.8 + resume support")
