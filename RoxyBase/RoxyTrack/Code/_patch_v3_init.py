p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\ppo_track2.py"
s=open(p,encoding="utf-8").read()

# 1) init log_std from BC output std
s=s.replace('''    actor.log_std = nn.Parameter(torch.full((ck["act_dim"],), -1.8))
    # замороженный BC-якорь (target-углы для warmup)''',
'''    # log_std по фактическому std выходов BC (по кэшу состояний)
    _std_init = torch.full((ck["act_dim"],), 0.11)
    try:
        _tr = np.load(os.path.join(BC, "cache_train.npz"))
        _Xb = torch.from_numpy(_tr["X"][:4000].astype(np.float32))
        with torch.no_grad():
            _outs = actor(_Xb).numpy()
        _s = _outs.std(0)
        _std_init = torch.clamp(torch.tensor(_s, dtype=torch.float32), 0.05, 0.30)
        print("log_std init from BC outputs: min %.3f max %.3f mean %.3f" % (float(_s.min()), float(_s.max()), float(_s.mean())), flush=True)
    except Exception as _e:
        print("log_std init fallback:", _e, flush=True)
    actor.log_std = nn.Parameter(torch.log(_std_init))
    # замороженный BC-якорь (target-углы для warmup)''')

# 2) adaptive KL with lr floor during first 100k
s=s.replace('''        if mkl > 1.5 * args.desired_kl: args.lr = max(1e-5, args.lr / 1.5)
        elif mkl < 0.5 * args.desired_kl: args.lr = min(1e-3, args.lr * 1.2)
        for g in opt.param_groups: g["lr"] = args.lr''',
'''        if mkl > 1.5 * args.desired_kl: args.lr = max(1e-6, args.lr / 1.5)
        elif mkl < 0.5 * args.desired_kl: args.lr = min(1e-3, args.lr * 1.2)
        if gstep < 100000:
            args.lr = max(args.lr, 3e-5)   # не даём lr упасть ниже 3e-5 на старте
        for g in opt.param_groups: g["lr"] = args.lr''')

# 3) defaults: desired_kl 0.02, ent 0.008, slices every 200k
s=s.replace('ap.add_argument("--ent", type=float, default=0.005)','ap.add_argument("--ent", type=float, default=0.008)')
s=s.replace('ap.add_argument("--desired_kl", type=float, default=0.01)','ap.add_argument("--desired_kl", type=float, default=0.02)')
s=s.replace('    slices = [50000, 100000, 200000, 300000, 400000]','    slices = list(range(200000, 2500001, 200000))')
s=s.replace('            slices.pop(0); slices.append(slices[-1] + 100000 if slices else 0)','            slices.pop(0)')
open(p,"w",encoding="utf-8").write(s); print("ppo_track2: log_std init, lr floor, desired_kl 0.02, ent 0.008, slices 200k")
