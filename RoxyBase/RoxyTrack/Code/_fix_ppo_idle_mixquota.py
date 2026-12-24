s=open('ppo_idle.py',encoding='utf-8').read()
old="""    p_idle = float(args.p_idle)
    v_idle = 0; v_walk = 0
    def next_mode():
        tot = v_idle + v_walk
        if tot == 0:
            return "idle" if p_idle >= 0.5 else "walk"
        return "idle" if (v_idle / tot) < p_idle else "walk"
    roll.start(mode=next_mode())"""
new="""    p_idle = float(args.p_idle)
    mix = {"idle": 0, "walk": 0}      # счётчики ТЕКУЩЕГО rollout (квота по шагам внутри батча)
    def next_mode():
        tot = mix["idle"] + mix["walk"]
        if tot == 0:
            return "idle" if p_idle >= 0.5 else "walk"
        return "idle" if (mix["idle"] / tot) < p_idle else "walk"
    roll.start(mode=next_mode())"""
assert old in s
s=s.replace(old,new,1)
old="""        for st in range(args.rollout):
            ob = torch.as_tensor(roll.obs[None], dtype=torch.float32)"""
new="""        mix["idle"] = 0; mix["walk"] = 0
        for st in range(args.rollout):
            ob = torch.as_tensor(roll.obs[None], dtype=torch.float32)"""
assert old in s
s=s.replace(old,new,1)
old="""            if _mode == "idle": n_idle_steps += 1; v_idle += 1
            else: n_walk_steps += 1; v_walk += 1"""
new="""            if _mode == "idle": n_idle_steps += 1; mix["idle"] += 1
            else: n_walk_steps += 1; mix["walk"] += 1"""
assert old in s
s=s.replace(old,new,1)
open('ppo_idle.py','w',encoding='utf-8').write(s)
import ast; ast.parse(s); print('mix controller -> per-rollout quota')
