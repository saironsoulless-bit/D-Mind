s=open('ppo_idle.py',encoding='utf-8').read()
old="""        start_iter = int(ck.get("global_step", 0)) // args.rollout
        print("resume", args.resume, "step", start_iter * args.rollout, flush=True)"""
new="""        # WARM START: это init, а не продолжение расписания — отсчёт шагов рана с 0
        start_iter = 0
        print("warm start (init weights)", args.resume, "internal step of ckpt:", int(ck.get("global_step", 0)), flush=True)"""
assert old in s
s=s.replace(old,new,1)
open('ppo_idle.py','w',encoding='utf-8').write(s)
import ast; ast.parse(s); print('warm start step counter reset to 0')
