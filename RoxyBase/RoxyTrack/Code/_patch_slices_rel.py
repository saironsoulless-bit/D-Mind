p=r"ppo_track2.py"
s=open(p,encoding="utf-8-sig").read()
s=s.replace('''    _start_g = start_iter * args.rollout
    slices = [x for x in range(200000, 2500001, 200000) if x > _start_g]''',
'''    _start_g = start_iter * args.rollout
    slices = list(range(int(_start_g) + 200000, int(_start_g) + args.steps + 1, 200000))''')
s=s.replace('        if gstep >= slices[0]:','        if slices and gstep >= slices[0]:')
open(p,"w",encoding="utf-8").write(s); print("slices relative to resume")
