p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\ppo_track2.py"
s=open(p,encoding="utf-8-sig").read()
s=s.replace('''        et = (d > 0.5) or (torso_up_y(quat) < 0.8) or (float(env.d.qpos[1]) < 0.6) or (c["e_pos"] > 0.8)''',
'''        _link_thr = self.link_thr   # ET-куррикулум: порог link-distance
        et = (d > _link_thr) or (torso_up_y(quat) < 0.8) or (float(env.d.qpos[1]) < 0.6) or (c["e_pos"] > 0.8)''')
s=s.replace('''        self.max_steps = max_steps; self.lam_reg = lam_reg
        self.ep_lens = []''','''        self.max_steps = max_steps; self.lam_reg = lam_reg
        self.link_thr = 0.5
        self.ep_lens = []''')
s=s.replace('ap.add_argument("--warmup", type=int, default=100000)',
'ap.add_argument("--warmup", type=int, default=100000)\n    ap.add_argument("--et_link", type=float, default=0.5)\n    ap.add_argument("--et_link_lo", type=float, default=0.5)\n    ap.add_argument("--et_link_hi", type=float, default=0.7)\n    ap.add_argument("--et_curriculum", type=int, default=0)   # 1 = 0.7 на 200k-400k, потом 0.5')
s=s.replace('''        lam_reg = min(1.0, gstep / max(1, args.warmup))''',
'''        lam_reg = min(1.0, gstep / max(1, args.warmup))
        if args.et_curriculum:
            roll.link_thr = args.et_link_hi if (200000 <= gstep < 400000) else args.et_link_lo
        else:
            roll.link_thr = args.et_link''')
open(p,"w",encoding="utf-8").write(s); print("ET curriculum param added")
