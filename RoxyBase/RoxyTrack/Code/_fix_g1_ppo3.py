p='g1_ppo.py'; s=open(p,encoding='utf-8').read()
old="""    for it in range(n_iter):
        gstep = (it + 1) * args.rollout
        roll.reset()
        for st in range(args.rollout):"""
new="""    for it in range(n_iter):
        gstep = (it + 1) * args.rollout
        OB = []; AC = []; LP = []; RW = []; TERM = []; VA = []; INF = []
        roll.reset()
        for st in range(args.rollout):"""
assert old in s; s=s.replace(old,new,1); open(p,'w',encoding='utf-8').write(s)
import ast; ast.parse(s); print('init ok')
