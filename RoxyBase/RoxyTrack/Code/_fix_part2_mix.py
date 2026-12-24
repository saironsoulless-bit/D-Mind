s=open('_make_ppo_idle_part2.py',encoding='utf-8').read()
old="""    roll.w_prog = float(args.w_prog)
    roll.start()
    n_iter = args.steps // args.rollout"""
new="""    roll.w_prog = float(args.w_prog)
    n_iter = args.steps // args.rollout
    v_idle = 0; v_walk = 0
    def next_mode():
        tot = v_idle + v_walk
        if tot == 0:
            return "idle" if p_idle >= 0.5 else "walk"
        return "idle" if (v_idle / tot) < p_idle else "walk"
    roll.start(mode=next_mode())"""
assert old in s
s=s.replace(old,new)
old="""            if _mode == "idle": n_idle_steps += 1
            else: n_walk_steps += 1"""
new="""            if _mode == "idle": n_idle_steps += 1; v_idle += 1
            else: n_walk_steps += 1; v_walk += 1"""
assert old in s
s=s.replace(old,new)
old="""                ep_log.append(_e)
                roll.start()"""
new="""                ep_log.append(_e)
                roll.start(mode=next_mode())"""
assert old in s
s=s.replace(old,new)
open('_make_ppo_idle_part2.py','w',encoding='utf-8').write(s)
print('part2 mix controller patched')
