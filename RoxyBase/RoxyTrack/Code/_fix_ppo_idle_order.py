s=open('ppo_idle.py',encoding='utf-8').read()
old="""    v_idle = 0; v_walk = 0
    def next_mode():"""
new="""    p_idle = float(args.p_idle)
    v_idle = 0; v_walk = 0
    def next_mode():"""
assert old in s
s=s.replace(old,new,1)
old="""    t0 = time.time(); _last_warm = -1; _vwarm = 0
    p_idle = float(args.p_idle)
    ladder = []"""
new="""    t0 = time.time(); _last_warm = -1; _vwarm = 0
    ladder = []"""
assert old in s
s=s.replace(old,new,1)
open('ppo_idle.py','w',encoding='utf-8').write(s)
import ast; ast.parse(s); print('p_idle order fixed')
