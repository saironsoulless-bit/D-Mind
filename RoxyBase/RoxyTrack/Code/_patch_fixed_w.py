p="ppo_ramp.py"
s=open(p,encoding="utf-8").read()
s=s.replace('''    ap.add_argument("--adaptive", type=int, default=1)''','''    ap.add_argument("--adaptive", type=int, default=1)
    ap.add_argument("--fixed_weights", type=int, default=1)   # 1 = финальные веса сразу (ramp пройден)''')
s=s.replace('''        roll.w = schedule(rel)''','''        roll.w = schedule(rel)
        if args.fixed_weights:
            roll.w = dict(pose=0.65, anchor=0.02, contact=0.25, flight=0.20, root=0.15, vel=0.15,
                          ee=0.15, com=0.15, cp=0.08)''')
open(p,"w",encoding="utf-8").write(s); print("fixed_weights flag added")
