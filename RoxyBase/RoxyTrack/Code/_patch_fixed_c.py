p="ppo_ramp.py"
s=open(p,encoding="utf-8").read()
old="""        if args.fixed_weights:
            roll.w = dict(pose=0.65, anchor=0.02, contact=0.25, flight=0.20, root=0.15, vel=0.15,
                          ee=0.15, com=0.15, cp=0.08)"""
new="""        if args.fixed_weights:
            # ВЕРСИЯ C (фиксированная): четко по ТЗ — vel 0.10, com 0.10, root 0.15, ee 0.15
            roll.w = dict(pose=0.65, anchor=0.02, contact=0.25, flight=0.20, root=0.15, vel=0.10,
                          ee=0.15, com=0.10, cp=0.08)"""
assert old in s; s=s.replace(old,new); open(p,"w",encoding="utf-8").write(s); print("fixed_weights -> version C (vel 0.10, com 0.10)")
