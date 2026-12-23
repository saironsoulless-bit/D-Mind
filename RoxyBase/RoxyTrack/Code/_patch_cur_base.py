p=r"ppo_track2.py"
s=open(p,encoding="utf-8-sig").read()
# curriculum отсчитывается от resume-точки, а не от 0
s=s.replace('''            _a = min(1.0, gstep / 200000.0)          # 0..1 за первые 200k''',
'''            _cur0 = start_iter * args.rollout
            _a = min(1.0, max(0.0, gstep - _cur0) / 200000.0)   # 0..1 за первые 200k ПОСЛЕ старта (учёт resume)''')
open(p,"w",encoding="utf-8").write(s); print("curriculum base = resume step")
