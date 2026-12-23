p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\ppo_track2.py"
s=open(p,encoding="utf-8").read()
old='''        if mkl > kl_hi:
            args.lr *= 0.5
        elif mkl < kl_lo:
            args.lr *= 1.1
        args.lr = min(args.lr_max, max(args.lr_floor, args.lr))   # постоянный пол и потолок'''
new='''        # аварийный клапан: при опасном KL разрешаем уход ниже штатного пола (до abs_floor)
        _lr_floor_now = args.lr_floor
        if mkl > 3.0 * args.desired_kl:
            _lr_floor_now = args.lr_abs_floor
        if mkl > kl_hi:
            args.lr *= 0.5
        elif mkl < kl_lo:
            args.lr *= 1.1
        args.lr = min(args.lr_max, max(_lr_floor_now, args.lr))'''
assert old in s; s=s.replace(old,new)
s=s.replace('ap.add_argument("--lr_floor", type=float, default=5e-5)','ap.add_argument("--lr_floor", type=float, default=5e-5)\n    ap.add_argument("--lr_abs_floor", type=float, default=1e-5)')
open(p,"w",encoding="utf-8").write(s); print("KL safety valve added (abs floor 1e-5)")
