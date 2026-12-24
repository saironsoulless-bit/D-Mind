s=open('ppo_idle.py',encoding='utf-8').read()
old="""            if not args.no_ladder:
                w_green = (s["walking_survival"] >= 0.02) and (s["frozen_episodes"] == 0)
                stand_ok = (st["surv_mean"] >= 4.0)
                old_p = p_idle
                if w_green and stand_ok and gstep >= 200000:
                    p_idle = max(0.25, round(p_idle * 0.75, 3))      # 0.5 -> 0.375 -> 0.28 (1:1 -> 1:2 -> 1:3)
                elif not w_green:
                    p_idle = min(0.667, round(p_idle * 1.5, 3))
                if p_idle != old_p:"""
new="""            if not args.no_ladder:
                w_green = (s["walking_survival"] >= 0.02) and (s["frozen_episodes"] == 0)
                stand_ok = (st["surv_mean"] >= 4.0)
                old_p = p_idle
                LADDER = [0.5, 1.0 / 3.0, 0.25, 0.2]   # 1:1 -> 1:2 -> 1:3 -> 1:4 (меньше idle = больше walking)
                # приказ: ходьба падает -> меньше stand (вниз по лестнице); STAND падает при зелёной ходьбе -> больше stand;
                # оба живы к 200k -> микс на ступень вниз (1:1 -> 1:2)
                if not w_green:
                    p_idle = round(max(0.25, p_idle - 0.1), 3)      # меньше stand, не поднимать
                elif not stand_ok:
                    p_idle = 0.667                                  # 2:1 больше stand
                elif gstep >= 200000:
                    cur = min(range(len(LADDER)), key=lambda i: abs(LADDER[i] - p_idle))
                    p_idle = round(LADDER[min(cur + 1, len(LADDER) - 1)], 3)
                if p_idle != old_p:"""
assert old in s
s=s.replace(old,new,1)
open('ppo_idle.py','w',encoding='utf-8').write(s)
import ast; ast.parse(s); print('ladder fixed')
