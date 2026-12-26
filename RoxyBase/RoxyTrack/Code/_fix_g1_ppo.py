p='g1_ppo.py'; s=open(p,encoding='utf-8').read()
a=s.index("        OB = []; AC = []; LP = []; RW = []; TERM = []; VA = []; INF = []")
b=s.index("        # redo rollout properly (pre-step obs)")
s=s[:a]+s[b:]
s=s.replace("        # redo rollout properly (pre-step obs)\n","")
s=s.replace("            ob_next, rew, term, trunc, info = roll.step(a_np)","            ob_next, rew, term, trunc, info = roll.step(a_np)\n            INF.append(info)")
s=s.replace("        OB = []; AC = []; LP = []; RW = []; TERM = []; VA = []\n        roll.reset()","        OB = []; AC = []; LP = []; RW = []; TERM = []; VA = []; INF = []\n        roll.reset()")
open(p,'w',encoding='utf-8').write(s)
import ast; ast.parse(s); print('cleaned; has INF list in loop:', 'INF = []' in s)
