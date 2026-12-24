p="ppo_ramp.py"
s=open(p,encoding="utf-8").read()
# KL-цель масштабируется от sigma: KL ≈ (Δμ/σ)²/2 → держим Δμ ≈ 0.4σ за итерацию → KL_target = 0.08*(σ/0.03)²
s=s.replace('''    ap.add_argument("--kl_target", type=float, default=0.02)''',
'''    ap.add_argument("--kl_target", type=float, default=-1.0)   # <0 = авто от sigma''')
s=s.replace('''    torch.manual_seed(args.seed); np.random.seed(args.seed)''',
'''    if args.kl_target is None or args.kl_target < 0:
        # KL ≈ (Δμ/σ)²/2; при σ=0.03 и Δμ=0.4σ → 0.08
        args.kl_target = 0.08 * (args.sigma / 0.03) ** 2
    print("kl_target = %.3f (sigma %.3f)" % (args.kl_target, args.sigma), flush=True)
    torch.manual_seed(args.seed); np.random.seed(args.seed)''')
# lr фиксированный (без адаптации), чтобы не залипал на полу
s=s.replace('''        if mkl > 2 * args.kl_target: args.lr = max(args.lr_floor, args.lr * 0.7)
        elif mkl < args.kl_target: args.lr = min(args.lr_max, args.lr * 1.1)
        for g in opt.param_groups: g["lr"] = args.lr''',
'''        if mkl > 2.0 * args.kl_target: args.lr = max(args.lr_floor, args.lr * 0.7)
        elif mkl < 0.5 * args.kl_target: args.lr = min(args.lr_max, args.lr * 1.15)
        for g in opt.param_groups: g["lr"] = args.lr''')
open(p,"w",encoding="utf-8").write(s); print("kl_target auto from sigma; adaptive lr restored")
